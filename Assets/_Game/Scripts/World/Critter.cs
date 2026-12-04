using UnityEngine;

namespace DungeonJam
{
    public enum CritterKind { Sheep, Chicken, Rabbit, Goat, Bird, Gull, Bat }

    // Живность на карте: овцы и куры в деревне, кролики и птицы на лугу, летучие мыши в пещере, козы в горах,
    // чайки над заливом. Ходячие бродят вокруг «дома» по земле (луч вниз), пасутся/клюют, отходят от ГГ;
    // птицы сидят на земле и взлетают, когда ГГ рядом; чайки и мыши всё время в воздухе.
    // Голоса — с затуханием по расстоянию (AudioManager.PlayAtDistance).
    // Части модели (необязательные): «Body», «Head», «WingL», «WingR»; у овец карты — только «Mesh».
    public class Critter : MonoBehaviour
    {
        public CritterKind kind;
        public Vector3 home;
        public float radius = 5f;

        private enum State { Idle, Walk, Graze, Flee, Fly, Land }

        private State state;
        private float timer, soundTimer, phase, hopT, speedMul, scare;
        private Vector3 target, velocity, flyCenter;
        private Transform body, head, wingL, wingR;
        private Vector3 bodyRest, headRestPos;
        private Quaternion headRest, bodyRestRot;
        private float pitch;
        private static readonly RaycastHit[] hits = new RaycastHit[12];

        public bool Flying => state == State.Fly || state == State.Land;
        private bool IsFlyer => kind == CritterKind.Bird || kind == CritterKind.Gull || kind == CritterKind.Bat;

        public static Critter Attach(GameObject go, CritterKind kind, Vector3 home, float radius)
        {
            var c = go.GetComponent<Critter>();
            if (c == null) c = go.AddComponent<Critter>();
            c.kind = kind;
            c.home = home;
            c.radius = radius;
            return c;
        }

        private void Start()
        {
            body = transform.Find("Body") ?? transform.Find("Mesh");
            head = transform.Find("Head");
            wingL = transform.Find("WingL");
            wingR = transform.Find("WingR");
            if (body != null) { bodyRest = body.localPosition; bodyRestRot = body.localRotation; }
            if (head != null) { headRest = head.localRotation; headRestPos = head.localPosition; }
            if (home == Vector3.zero) home = transform.position;
            phase = Random.value * 100f;
            pitch = Random.Range(0.9f, 1.12f);
            speedMul = Random.Range(0.85f, 1.15f);
            soundTimer = Random.Range(2f, 10f);
            flyCenter = home;
            switch (kind)
            {
                case CritterKind.Gull:
                case CritterKind.Bat:
                    state = State.Fly;
                    break;
                default:
                    state = State.Idle;
                    timer = Random.Range(0.5f, 3f);
                    if (kind != CritterKind.Bird) transform.position = Ground(transform.position, transform.position.y);
                    break;
            }
        }

        // ------------------------------------------------------------------ кадр
        private void Update()
        {
            Vector3 listener = AudioManager.ListenerPos();
            float far = (transform.position - listener).sqrMagnitude;
            if (far > 80f * 80f) return; // далеко от ГГ — не тратим кадр

            float dt = Time.deltaTime;
            Vector3 hero = listener;
            var gm = GameManager.Instance;
            bool heroHere = gm != null && gm.Hero != null && gm.Hero.gameObject.activeInHierarchy;
            float heroDist = heroHere ? CombatUtil.Flat(hero - transform.position).magnitude : 999f;

            switch (kind)
            {
                case CritterKind.Gull: UpdateGull(dt); break;
                case CritterKind.Bat: UpdateBat(dt); break;
                case CritterKind.Bird: UpdateBird(dt, hero, heroDist); break;
                default: UpdateWalker(dt, hero, heroDist); break;
            }
            Voice(dt, heroDist);
        }

        private void Voice(float dt, float heroDist)
        {
            soundTimer -= dt;
            if (soundTimer > 0f) return;
            SoundId id;
            float min, max, vol = 1f;
            switch (kind)
            {
                case CritterKind.Sheep: id = SoundId.Baa; min = 6f; max = 16f; break;
                case CritterKind.Goat: id = SoundId.GoatBleat; min = 7f; max = 18f; break;
                case CritterKind.Chicken: id = SoundId.Cluck; min = 3f; max = 9f; vol = 0.8f; break;
                case CritterKind.Bird: id = SoundId.Chirp; min = 3f; max = 8f; vol = 0.8f; break;
                case CritterKind.Gull: id = SoundId.Gull; min = 6f; max = 14f; break;
                case CritterKind.Bat: id = SoundId.BatSqueak; min = 3f; max = 8f; vol = 0.8f; break;
                default: soundTimer = 999f; return; // кролики молчат
            }
            soundTimer = Random.Range(min, max);
            float maxDist = kind == CritterKind.Gull ? 30f : 18f;
            AudioManager.PlayAtDistance(id, transform.position, vol, pitch, maxDist);
        }

        // ------------------------------------------------------------------ ходячие
        private float WalkSpeed
        {
            get
            {
                switch (kind)
                {
                    case CritterKind.Chicken: return 1.5f;
                    case CritterKind.Rabbit: return 2.2f;
                    case CritterKind.Goat: return 1.2f;
                    default: return 0.8f;
                }
            }
        }

        private float FleeDistance
        {
            get
            {
                switch (kind)
                {
                    case CritterKind.Rabbit: return 4.5f;
                    case CritterKind.Chicken: return 2.8f;
                    default: return 2.2f;
                }
            }
        }

        private float MaxStep => kind == CritterKind.Goat ? 1.3f : kind == CritterKind.Rabbit ? 0.7f : 0.55f;

        private void UpdateWalker(float dt, Vector3 hero, float heroDist)
        {
            if (heroDist < FleeDistance && state != State.Flee)
            {
                Vector3 away = CombatUtil.Flat(transform.position - hero);
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                Vector3 to = transform.position + away.normalized * Random.Range(2.5f, 4.5f);
                // Убегает, но не слишком далеко от дома.
                Vector3 fromHome = CombatUtil.Flat(to - home);
                if (fromHome.magnitude > radius * 1.5f) to = home + fromHome.normalized * radius * 1.5f;
                target = to;
                state = State.Flee;
                timer = 3f;
                if (kind == CritterKind.Chicken) AudioManager.PlayAtDistance(SoundId.Cluck, transform.position, 1f, pitch * 1.25f);
            }

            switch (state)
            {
                case State.Idle:
                    timer -= dt;
                    Settle(dt);
                    if (timer <= 0f) PickNext();
                    break;
                case State.Graze:
                    timer -= dt;
                    Graze(dt);
                    if (timer <= 0f) PickNext();
                    break;
                case State.Walk:
                case State.Flee:
                    timer -= dt;
                    float speed = WalkSpeed * speedMul * (state == State.Flee ? 2.2f : 1f);
                    if (!Step(dt, speed) || timer <= 0f)
                    {
                        state = State.Idle;
                        timer = Random.Range(0.6f, 2.5f);
                    }
                    break;
            }
        }

        private void PickNext()
        {
            float r = Random.value;
            if (r < 0.4f)
            {
                state = State.Graze;
                timer = Random.Range(2f, 5f);
                return;
            }
            Vector2 c = Random.insideUnitCircle * radius;
            target = home + new Vector3(c.x, 0f, c.y);
            state = State.Walk;
            timer = 8f;
        }

        /// <summary>Шаг к цели по земле. false — дошёл или упёрся (стена, обрыв, вода).</summary>
        private bool Step(float dt, float speed)
        {
            Vector3 to = CombatUtil.Flat(target - transform.position);
            float dist = to.magnitude;
            if (dist < 0.25f) return false;
            Vector3 dir = to / dist;
            // Кролик скачет: движется только в фазе прыжка.
            float move = speed * dt;
            if (kind == CritterKind.Rabbit)
            {
                hopT += dt / 0.32f;
                float s = Mathf.Repeat(hopT, 1f);
                move = speed * dt * (s < 0.7f ? 1.4f : 0.1f);
            }
            Vector3 next = transform.position + dir * Mathf.Min(move, dist);
            Vector3 eye = transform.position + Vector3.up * 0.4f;
            if (Blocked(eye, dir, 0.6f)) return false;
            Vector3 g = Ground(next, transform.position.y, out bool ok);
            float dy = g.y - transform.position.y;
            if (!ok || dy > MaxStep || dy < -2.2f) return false;
            transform.position = g;
            var look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 360f * dt);
            Animate(dt, true);
            return true;
        }

        private bool Blocked(Vector3 from, Vector3 dir, float dist)
        {
            int n = Physics.RaycastNonAlloc(from, dir, hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<Critter>() != null) continue;
                return true;
            }
            return false;
        }

        private void Settle(float dt) => Animate(dt, false);

        private void Graze(float dt)
        {
            // Овцы и козы щиплют траву, куры клюют, кролики принюхиваются.
            float t = Time.time + phase;
            if (head != null)
            {
                float peck = kind == CritterKind.Chicken ? Mathf.Max(0f, Mathf.Sin(t * 9f)) * 55f : (Mathf.Sin(t * 1.3f) * 0.5f + 0.5f) * 40f + 15f;
                head.localRotation = headRest * Quaternion.Euler(peck, 0f, 0f);
            }
            else if (body != null)
            {
                float tilt = kind == CritterKind.Rabbit ? Mathf.Sin(t * 12f) * 2f : 6f + Mathf.Sin(t * 1.5f) * 2f;
                body.localRotation = bodyRestRot * Quaternion.Euler(tilt, 0f, 0f);
            }
            if (body != null) body.localPosition = Vector3.Lerp(body.localPosition, bodyRest, dt * 8f);
        }

        private void Animate(float dt, bool moving)
        {
            float t = Time.time + phase;
            if (body != null)
            {
                Vector3 p = bodyRest;
                if (moving)
                {
                    if (kind == CritterKind.Rabbit)
                    {
                        float s = Mathf.Repeat(hopT, 1f);
                        p.y += s < 0.7f ? Mathf.Sin(s / 0.7f * Mathf.PI) * 0.3f : 0f;
                    }
                    else p.y += Mathf.Abs(Mathf.Sin(t * (kind == CritterKind.Chicken ? 16f : 9f))) * 0.05f;
                }
                body.localPosition = Vector3.Lerp(body.localPosition, p, dt * 14f);
                body.localRotation = Quaternion.Slerp(body.localRotation, bodyRestRot, dt * 6f);
            }
            if (head != null)
            {
                var r = headRest;
                if (kind == CritterKind.Chicken && moving) r *= Quaternion.Euler(Mathf.Sin(t * 16f) * 12f, 0f, 0f);
                head.localRotation = Quaternion.Slerp(head.localRotation, r, dt * 10f);
            }
        }

        // ------------------------------------------------------------------ птицы
        private void UpdateBird(float dt, Vector3 hero, float heroDist)
        {
            switch (state)
            {
                case State.Fly:
                {
                    timer -= dt;
                    float t = Time.time * 0.5f + phase;
                    Vector3 goal = flyCenter + new Vector3(Mathf.Sin(t) * radius, 6f + Mathf.Sin(t * 1.9f) * 1.5f, Mathf.Cos(t * 0.8f) * radius);
                    FlyTowards(goal, 6f, dt);
                    Flap(14f, 60f);
                    if (timer <= 0f)
                    {
                        Vector2 c = Random.insideUnitCircle * radius;
                        target = Ground(home + new Vector3(c.x, 0f, c.y), home.y);
                        state = State.Land;
                    }
                    break;
                }
                case State.Land:
                {
                    FlyTowards(target, 4f, dt);
                    Flap(10f, 45f);
                    if ((transform.position - target).sqrMagnitude < 0.04f)
                    {
                        transform.position = target;
                        velocity = Vector3.zero;
                        state = State.Idle;
                        timer = Random.Range(1f, 3f);
                        Fold();
                    }
                    break;
                }
                default:
                {
                    if (heroDist < 5f)
                    {
                        // Вспорхнули: стайка поднимается и кружит, пока ГГ не уйдёт.
                        state = State.Fly;
                        timer = Random.Range(7f, 12f);
                        flyCenter = home + CombatUtil.Flat(home - hero).normalized * radius;
                        AudioManager.PlayAtDistance(SoundId.BirdFlap, transform.position, 1f, pitch);
                        AudioManager.PlayAtDistance(SoundId.Chirp, transform.position, 0.8f, pitch * 1.1f);
                        break;
                    }
                    timer -= dt;
                    if (state == State.Graze) Graze(dt);
                    else Animate(dt, false);
                    if (timer > 0f) break;
                    // Короткий подскок на новое место или клюёт.
                    if (Random.value < 0.5f)
                    {
                        state = State.Graze;
                        timer = Random.Range(1f, 2.5f);
                    }
                    else
                    {
                        Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                        Vector3 p = transform.position + dir * Random.Range(0.3f, 0.8f);
                        if (CombatUtil.Flat(p - home).magnitude < radius)
                        {
                            Vector3 g = Ground(p, transform.position.y, out bool ok);
                            if (ok && Mathf.Abs(g.y - transform.position.y) < 0.4f)
                            {
                                transform.position = g;
                                transform.rotation = Quaternion.LookRotation(dir);
                            }
                        }
                        state = State.Idle;
                        timer = Random.Range(0.5f, 2f);
                    }
                    break;
                }
            }
        }

        private void UpdateGull(float dt)
        {
            // Медленные широкие круги над заливом, крылья в основном расправлены (парят), иногда взмахи.
            float t = Time.time * 0.12f * speedMul + phase;
            Vector3 goal = home + new Vector3(Mathf.Sin(t) * radius, Mathf.Sin(t * 2.3f) * 1.2f, Mathf.Cos(t) * radius * 0.7f);
            FlyTowards(goal, 7f, dt);
            float flapping = Mathf.Sin(Time.time * 0.6f + phase) > 0.55f ? 1f : 0f;
            if (flapping > 0f) Flap(6f, 35f);
            else Glide(dt);
        }

        private void UpdateBat(float dt)
        {
            // Быстрые рваные петли под сводом пещеры.
            float t = Time.time * 0.55f * speedMul + phase;
            Vector3 goal = home + new Vector3(Mathf.Sin(t) * radius + Mathf.Sin(t * 3.7f) * 1.2f, Mathf.Sin(t * 2.3f) * 1.2f,
                Mathf.Sin(t * 1.7f + 1.3f) * radius * 0.7f + Mathf.Cos(t * 4.1f) * 0.8f);
            FlyTowards(goal, 9f, dt, 4f);
            Flap(11f, 55f);
        }

        private void FlyTowards(Vector3 goal, float maxSpeed, float dt, float agility = 2.5f)
        {
            Vector3 to = goal - transform.position;
            velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(to * 2f, maxSpeed), dt * agility);
            transform.position += velocity * dt;
            Vector3 flat = CombatUtil.Flat(velocity);
            if (flat.sqrMagnitude > 0.01f)
            {
                // Крен в повороте.
                float turn = Vector3.SignedAngle(transform.forward, flat, Vector3.up);
                var look = Quaternion.LookRotation(flat) * Quaternion.Euler(0f, 0f, Mathf.Clamp(-turn * 0.6f, -30f, 30f));
                transform.rotation = Quaternion.Slerp(transform.rotation, look, dt * 5f);
            }
        }

        private void Flap(float rate, float amp)
        {
            if (wingL == null || wingR == null) return;
            float a = Mathf.Sin(Time.time * rate + phase) * amp;
            wingL.localRotation = Quaternion.Euler(0f, 0f, a);
            wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
        }

        private void Glide(float dt)
        {
            if (wingL == null || wingR == null) return;
            float a = 8f + Mathf.Sin(Time.time * 1.5f + phase) * 4f;
            wingL.localRotation = Quaternion.Slerp(wingL.localRotation, Quaternion.Euler(0f, 0f, a), dt * 4f);
            wingR.localRotation = Quaternion.Slerp(wingR.localRotation, Quaternion.Euler(0f, 0f, -a), dt * 4f);
        }

        private void Fold()
        {
            if (wingL == null || wingR == null) return;
            wingL.localRotation = Quaternion.Euler(0f, 0f, 75f);
            wingR.localRotation = Quaternion.Euler(0f, 0f, -75f);
        }

        // ------------------------------------------------------------------ земля
        private Vector3 Ground(Vector3 p, float nearY) => Ground(p, nearY, out _);

        /// <summary>Точка земли под p, ближайшая по высоте к nearY (крыши и кроны не считаются). ok=false — нет земли или вода.</summary>
        private Vector3 Ground(Vector3 p, float nearY, out bool ok)
        {
            ok = false;
            Vector3 from = new Vector3(p.x, nearY + 2.5f, p.z);
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 7f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 result = p;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<Critter>() != null || c.GetComponentInParent<PlayerController>() != null) continue;
                float d = Mathf.Abs(hits[i].point.y - nearY);
                if (d >= best) continue;
                best = d;
                result = hits[i].point;
                ok = c.name.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                     c.transform.root.name.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) < 0;
            }
            return result;
        }
    }
}

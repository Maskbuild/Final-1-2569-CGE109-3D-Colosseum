using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Gladiator/cultist archer: maintains preferred bow range and fires physical arrows.
    /// </summary>
    public class RangedArcherEnemy : EnemyBase
    {
        [Header("Archer Tuning")]
        [SerializeField] private EnemyProjectile arrowPrefab;
        [SerializeField] private float arrowSpeed = 24f;
        [SerializeField] private Color shaftColor = new Color(0.55f, 0.35f, 0.18f);

        private bool _isDrawing;
        private float _releaseTime;
        private float _nextShotTime;
        private int _strafeSign = 1;
        private float _nextStrafeFlipTime;

        protected override void Start()
        {
            base.Start();
            _strafeSign = UnityEngine.Random.value < 0.5f ? 1 : -1;
        }

        protected override void OnStunned(float duration)
        {
            _isDrawing = false;
            EnemySquadCoordinator.Instance.ReleaseRangedToken(this);
        }

        protected override void TickAI(float dt)
        {
            float dist = FlatDistanceToPlayer();
            float attackRange = data != null ? data.AttackRange : 16f;
            float minRange = data != null && data.PreferredMinDistance > 0f ? data.PreferredMinDistance : 5.5f;
            float stopDist = data != null ? data.StoppingDistance : 11f;

            if (_isDrawing)
            {
                StopMoving();
                FacePlayer();

                if (Time.time >= _releaseTime)
                {
                    _isDrawing = false;
                    float cooldown = data != null ? data.AttackCooldown : 1.75f;
                    _nextShotTime = Time.time + cooldown;
                    FireArrow(DirectionToPlayerAimPoint());
                    EnemySquadCoordinator.Instance.ReleaseRangedToken(this);
                }
                return;
            }

            if (TryEscapeDangerZone(1.1f))
            {
                return;
            }

            bool clearShot = HasClearShotToPlayer(out bool blockedByAlly);

            if (dist > stopDist)
            {
                MoveToward(GetEffectiveTargetPosition());
            }
            else if (dist < minRange)
            {
                Vector3 awayDir = transform.position - PlayerTarget.position;
                awayDir.y = 0f;
                if (awayDir.sqrMagnitude > 0.001f)
                {
                    MoveToward(transform.position + awayDir.normalized * 4f, 0.85f);
                }
                FacePlayer();
            }
            else if (!clearShot)
            {
                // Reposition laterally around walls or allies to get a clean line of fire
                if (Time.time >= _nextStrafeFlipTime)
                {
                    _nextStrafeFlipTime = Time.time + 2.4f;
                    if (!blockedByAlly) _strafeSign = -_strafeSign;
                }
                Vector3 toPlayer = (PlayerTarget.position - transform.position);
                toPlayer.y = 0f;
                Vector3 lateral = Vector3.Cross(Vector3.up, toPlayer.normalized) * _strafeSign;
                MoveToward(transform.position + lateral * 3f, 0.75f);
            }
            else
            {
                StopMoving();
                FacePlayer();
            }

            if (dist <= attackRange && clearShot && Time.time >= _nextShotTime)
            {
                if (EnemySquadCoordinator.Instance.TryRequestRangedToken(this))
                {
                    _isDrawing = true;
                    float windup = data != null ? data.AttackWindup : 0.42f;
                    _releaseTime = Time.time + windup;
                    StopMoving();
                }
            }
        }

        private void FireArrow(Vector3 dir)
        {
            Vector3 spawnPos = transform.position + Vector3.up * 1.4f + dir * 0.6f;
            float dmg = GetAttackDamage(14f);

            EnemyProjectile proj;
            if (arrowPrefab != null)
            {
                proj = Instantiate(arrowPrefab, spawnPos, Quaternion.identity);
            }
            else
            {
                GameObject arrow = new GameObject("EnemyArrow");
                arrow.transform.position = spawnPos;

                GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                shaft.transform.SetParent(arrow.transform, false);
                shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                shaft.transform.localScale = new Vector3(0.05f, 0.45f, 0.05f);
                if (shaft.TryGetComponent(out Collider col)) Destroy(col);
                if (shaft.TryGetComponent(out Renderer rend)) rend.material.color = shaftColor;

                proj = arrow.AddComponent<EnemyProjectile>();
            }

            proj.Launch(dir, arrowSpeed, dmg, gameObject);
        }
    }
}

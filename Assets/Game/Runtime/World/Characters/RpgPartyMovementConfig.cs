using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>Mainline party movement and formation tuning shared by every exploration scene.</summary>
    [CreateAssetMenu(menuName = "RPG/World/Party Movement Config", fileName = "RpgPartyMovementConfig")]
    public sealed class RpgPartyMovementConfig : ScriptableObject
    {
        public const string ResourcePath = "World/RpgPartyMovementConfig";

        [SerializeField] private Vector2 secondFollowerOffset;
        [SerializeField] private Vector2 thirdFollowerOffset;
        [SerializeField, Min(0f)] private float formationFollowSpeed;
        [SerializeField, Min(0f)] private float followerLagSeconds;
        [SerializeField, Min(0.01f)] private float walkFrameSeconds;
        [SerializeField, Min(0f)] private float leaderMoveSpeed;
        [SerializeField, Range(0f, 1f)] private float carryingSpeedMultiplier;
        [SerializeField, Min(0f)] private float battleStepDistance;

        private static RpgPartyMovementConfig cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            cached = null;
        }

        public static RpgPartyMovementConfig Load()
        {
            if (cached == null)
                cached = Resources.Load<RpgPartyMovementConfig>(ResourcePath);
            if (cached == null)
                throw new InvalidOperationException("Missing Assets/Game/Resources/World/RpgPartyMovementConfig.asset");
            return cached;
        }

        public Vector2 SecondFollowerOffset => secondFollowerOffset;
        public Vector2 ThirdFollowerOffset => thirdFollowerOffset;
        public float FormationFollowSpeed => formationFollowSpeed;
        public float FollowerLagSeconds => followerLagSeconds;
        public float WalkFrameSeconds => walkFrameSeconds;
        public float LeaderMoveSpeed => leaderMoveSpeed;
        public float CarryingSpeedMultiplier => carryingSpeedMultiplier;
        public float BattleStepDistance => battleStepDistance;
    }
}

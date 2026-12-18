using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Echo Well rescue quest identity and experience reward amount.
    /// The general ORK experience status index belongs to <see cref="OrkPartyBridge"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "RPG/EchoWell/Rescue Config", fileName = "EchoWellRescueConfig")]
    public sealed class EchoWellRescueConfig : ScriptableObject
    {
        public const string ResourcePath = "Trial/EchoWellRescueConfig";

        [SerializeField] private string rescueQuestGuid;
        [SerializeField] private int rescueExperience;

        private static EchoWellRescueConfig cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            cached = null;
        }
        public static EchoWellRescueConfig Load()
        {
            if (cached == null)
                cached = Resources.Load<EchoWellRescueConfig>(ResourcePath);
            if (cached == null)
                throw new InvalidOperationException("Missing Assets/Game/Resources/Trial/EchoWellRescueConfig.asset");
            return cached;
        }

        public string RescueQuestGuid => rescueQuestGuid;
        public int RescueExperience => rescueExperience;
    }
}

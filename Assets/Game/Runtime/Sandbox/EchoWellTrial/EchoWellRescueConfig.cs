using System;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Echo Well rescue quest and experience reward data. Still read by mainline
    /// <see cref="OrkPartyBridge"/> (ExperienceStatus is the general ORK experience
    /// status index); moving those values to a mainline home is a later isolation step.
    /// </summary>
    [CreateAssetMenu(menuName = "RPG/EchoWell/Rescue Config", fileName = "EchoWellRescueConfig")]
    public sealed class EchoWellRescueConfig : ScriptableObject
    {
        public const string ResourcePath = "Trial/EchoWellRescueConfig";

        [SerializeField] private string rescueQuestGuid;
        [SerializeField] private int rescueExperience;
        [SerializeField] private int experienceStatus;

        private static EchoWellRescueConfig cached;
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
        public int ExperienceStatus => experienceStatus;
    }
}

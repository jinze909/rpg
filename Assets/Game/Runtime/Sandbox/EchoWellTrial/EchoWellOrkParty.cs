using System;
using System.Collections.Generic;
using GamingIsLove.Makinom;
using GamingIsLove.ORKFramework;
using GamingIsLove.ORKFramework.Components;
using UnityEngine;

namespace Rpg.Runtime
{
    /// <summary>
    /// Saved scene compatibility component. Original MonoScript GUID and inherited
    /// ORK asset fields remain; 2D physics and companion sprites have own owners.
    /// Owns the Echo Well trial rescue quest so the mainline party bridge never
    /// reads <see cref="EchoWellRescueConfig"/>.
    /// </summary>
    public sealed class EchoWellOrkParty : OrkPartyBridge, IOrkPartyRosterProvider
    {
        OrkPartyRoster IOrkPartyRosterProvider.CreateRoster(RpgPartyMovementConfig movement) =>
            EchoWellRoster.Create(movement);

        internal OrkRoleEncounter RoleEncounter { get; set; }
        internal static bool HasRoleEncounter(OrkPartyBridge bridge) =>
            bridge is EchoWellOrkParty trial && trial.RoleEncounter != null;

        protected override bool CustomFormationActive => RoleEncounter != null && RoleEncounter.IsConfigured;
        protected override string DefaultAllyLabel => RpgUiLocalization.Get("battle.rescuer");
        protected override string DefaultEnemyLabel => RpgUiLocalization.Get("battle.beast");

        public new static bool HasLiveEncounterActors(IReadOnlyList<GameObject> partyActors, GameObject beast) =>
            partyActors?.Count == EchoWellRoster.Rescuers && OrkPartyBridge.HasLiveEncounterActors(partyActors, beast);


        public static string RescueQuestGuid => EchoWellRescueConfig.Load().RescueQuestGuid;
        public static int RescueExperience => EchoWellRescueConfig.Load().RescueExperience;

        public static bool RescueSettled => ORK.Initialized &&
            ORK.Game.Quests.GetQuest(ORK.Quests.Get(RescueQuestGuid))?.IsFinished() == true;

        // Trial saves from before the authored prototype combatant used ORK
        // combatant 0; keep their banked experience once the rescue is settled.
        protected override bool TransferLegacyPrototypeExperience => RescueSettled;

        public bool SettleRescue()
        {
            if (!IsReady)
                return false;
            QuestSetting setting = ORK.Quests.Get(RescueQuestGuid);
            if (setting == null)
                throw new InvalidOperationException("The EchoWell rescue quest asset is missing.");

            var quests = ORK.Game.Quests;
            Quest quest = quests.GetQuest(setting);
            if (quest?.IsFinished() == true)
            {
                // Completing a quest is persistent, but the scene's playable
                // party is newly registered after load/re-entry. Keep ORK's
                // active player group attached to those actors even when no
                // second reward is due.
                AssignPlayerGroup();
                return true;
            }

            AssignPlayerGroup();
            if (quest == null)
            {
                quests.AddQuest(setting, true, false, false);
                quest = quests.GetQuest(setting);
            }
            if (quest == null)
                return false;

            var reward = setting.reward;
            var authoredExperience = reward.experience;
            if (authoredExperience.Length == 0)
            {
                var experience = new QuestExperienceReward
                {
                    combatantScope = MenuCombatantScope.Group,
                    rewardValue = new FloatValue<GameObjectSelection>(RescueExperience)
                };
                experience.status.SetAsset(ORK.StatusValues.GetAsset(ExperienceStatus));
                reward.experience = new[] { experience };
            }
            try
            {
                // ORK grants rewards synchronously inside SetFinished.
                quest.SetFinished(members[0], false, false, true, false, false);
            }
            finally
            {
                if (authoredExperience.Length == 0)
                    reward.experience = authoredExperience;
            }
            return quest.IsFinished();
        }
    }
}

using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Mainline party movement tuning lives outside the Echo Well sandbox and keeps
    /// the exact values the trial shipped with; the trial keeps only its rescue data.
    /// </summary>
    public sealed class RpgPartyMovementConfigTests
    {
        private const string MovementScriptGuid = "57f604a3b9644bb8af83fd19b9e91e46";
        private const string MovementAssetGuid = "bd91e7c6fb484db9a3d397e21e6071ae";
        private const string MovementAssetPath = "Assets/Game/Resources/World/RpgPartyMovementConfig.asset";
        private const string RescueAssetPath = "Assets/Game/Resources/Trial/EchoWellRescueConfig.asset";

        [Test]
        public void MovementConfigLoadsTheUnchangedFormationAndStepValues()
        {
            RpgPartyMovementConfig config = RpgPartyMovementConfig.Load();

            Assert.That(config, Is.Not.Null);
            Assert.That(config.name, Is.EqualTo("RpgPartyMovementConfig"));
            Assert.That(config.SecondFollowerOffset, Is.EqualTo(new Vector2(-0.45f, -0.48f)));
            Assert.That(config.ThirdFollowerOffset, Is.EqualTo(new Vector2(-0.45f, 0.48f)));
            Assert.That(config.FormationFollowSpeed, Is.EqualTo(4.5f));
            Assert.That(config.FollowerLagSeconds, Is.EqualTo(0.05f));
            Assert.That(config.WalkFrameSeconds, Is.EqualTo(0.15f));
            Assert.That(config.LeaderMoveSpeed, Is.EqualTo(4f));
            Assert.That(config.CarryingSpeedMultiplier, Is.EqualTo(0.7f));
            Assert.That(config.BattleStepDistance, Is.EqualTo(0.5f));
            Assert.That(OrkPartyBridge.BattleStepDistance, Is.EqualTo(0.5f));
            Assert.That(Resources.Load<RpgPartyMovementConfig>(RpgPartyMovementConfig.ResourcePath),
                Is.SameAs(config));
        }

        [Test]
        public void MovementConfigKeepsItsGuidsAndHasNoTrialRescueFields()
        {
            RpgPartyMovementConfig config = RpgPartyMovementConfig.Load();

            Assert.That(AssetDatabase.GetAssetPath(config), Is.EqualTo(MovementAssetPath));
            Assert.That(AssetDatabase.AssetPathToGUID(MovementAssetPath), Is.EqualTo(MovementAssetGuid),
                "The moved asset keeps its original GUID.");
            using var serialized = new SerializedObject(config);
            Assert.That(serialized.FindProperty("rescueQuestGuid"), Is.Null);
            Assert.That(serialized.FindProperty("rescueExperience"), Is.Null);
            Assert.That(serialized.FindProperty("experienceStatus"), Is.Null);
            Assert.That(serialized.FindProperty("battleStepDistance"), Is.Not.Null);
        }

        [Test]
        public void MovementConfigScriptLivesInMainlineWorldNotTheSandbox()
        {
            MonoScript script = MonoScript.FromScriptableObject(RpgPartyMovementConfig.Load());
            Assert.That(script, Is.Not.Null);
            Assert.That(script.GetClass(), Is.EqualTo(typeof(RpgPartyMovementConfig)));
            string path = AssetDatabase.GetAssetPath(script);

            Assert.That(path, Is.EqualTo("Assets/Game/Runtime/World/Characters/RpgPartyMovementConfig.cs"));
            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(MovementScriptGuid),
                "The renamed script keeps its original GUID so serialized references survive.");
            Assert.That(typeof(RpgPartyMovementConfig).Namespace, Is.EqualTo("Rpg.Runtime"));
            Assert.That(typeof(RpgPartyMovementConfig).Assembly.GetName().Name, Is.EqualTo("Rpg.Runtime"));
        }

        [Test]
        public void TrialRescueConfigRetainsItsRewardWithoutOwningTheSharedExperienceStatus()
        {
            EchoWellRescueConfig rescue = EchoWellRescueConfig.Load();

            Assert.That(rescue, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(rescue), Is.EqualTo(RescueAssetPath));
            Assert.That(rescue.RescueQuestGuid, Is.EqualTo("f73158e9-7036-48d4-bebc-dd9532340dbc"));
            Assert.That(rescue.RescueExperience, Is.EqualTo(10));
            Assert.That(new SerializedObject(rescue).FindProperty("experienceStatus"), Is.Null);
            Assert.That(OrkPartyBridge.RescueQuestGuid, Is.EqualTo(rescue.RescueQuestGuid));
            Assert.That(OrkPartyBridge.RescueExperience, Is.EqualTo(10));
            Assert.That(OrkPartyBridge.ExperienceStatus, Is.EqualTo(4));
            Assert.That(AssetDatabase.LoadMainAssetAtPath(
                $"Assets/Gaming Is Love/_Data/Status Value/{OrkPartyBridge.ExperienceStatus} - EXP.asset"), Is.Not.Null);
            string scriptPath = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(rescue));
            Assert.That(scriptPath, Does.StartWith("Assets/Game/Runtime/Sandbox/EchoWellTrial/"),
                "Rescue data lives with the trial; OrkPartyBridge still reads it until a later isolation step.");
        }
    }
}

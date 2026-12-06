using NUnit.Framework;
using Rpg.Soundwell;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgLiveSaveBookFeatherQuillSealOverhaulTests
    {
        [Test]
        public void SaveBookSeal_IsDormantByDefault_TriggersQuillAndSeal_SnapsToPixelGrid_AndClearsCleanly()
        {
            var host = new GameObject("SaveBookSealTestHost");
            try
            {
                var overhaul = host.AddComponent<RpgLiveSaveBookFeatherQuillSealOverhaul>();
                Assert.IsFalse(overhaul.IsPlayingSeal);
                Assert.IsNotNull(overhaul.SealRenderer);
                Assert.IsNotNull(overhaul.QuillRenderer);
                Assert.AreEqual(3, overhaul.GlintRendererCount);
                Assert.IsFalse(overhaul.SealRenderer.enabled);
                Assert.IsFalse(overhaul.QuillRenderer.enabled);

                overhaul.TriggerSaveSeal(new Vector3(3.17f, -1.42f, 0f), 1.3f);
                Assert.IsTrue(overhaul.IsPlayingSeal);
                Assert.IsTrue(overhaul.SealRenderer.enabled);
                Assert.IsTrue(overhaul.QuillRenderer.enabled);
                Assert.AreEqual(FilterMode.Point, overhaul.SealRenderer.sprite.texture.filterMode);
                Assert.AreEqual(FilterMode.Point, overhaul.QuillRenderer.sprite.texture.filterMode);

                overhaul.StepSimulation(0.35f);
                Vector3 sealPos = overhaul.SealRenderer.transform.position;
                Vector3 quillPos = overhaul.QuillRenderer.transform.position;
                Assert.AreEqual(Mathf.Round(sealPos.x * 16f) / 16f, sealPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(sealPos.y * 16f) / 16f, sealPos.y, 1e-4f);
                Assert.AreEqual(Mathf.Round(quillPos.x * 16f) / 16f, quillPos.x, 1e-4f);
                Assert.AreEqual(Mathf.Round(quillPos.y * 16f) / 16f, quillPos.y, 1e-4f);

                overhaul.StepSimulation(1.1f);
                Assert.IsFalse(overhaul.IsPlayingSeal);
                Assert.IsFalse(overhaul.SealRenderer.enabled);
                Assert.IsFalse(overhaul.QuillRenderer.enabled);
            }
            finally
            {
                Object.DestroyImmediate(host);
                RpgLiveSaveBookFeatherQuillSealOverhaul.ReleaseCachedSprites();
            }
        }
    }
}

using NUnit.Framework;
using UnityEngine;
using XrMusicViz.Core;
using XrMusicViz.Look;
using XrMusicViz.Visuals;

namespace XrMusicViz.Tests
{
    public sealed class ExpansionChecksTests
    {
        [Test]
        public void CoreChecks_Pass()
        {
            CoreChecks.Run();
        }

        [Test]
        public void SceneBrowser_EveryRegisteredThumbnailLoads()
        {
            foreach (var scene in VisualCatalogContract.Entries)
            {
                var preview = Resources.Load<Texture2D>("Thumbs/" + HudCopy.ThumbnailKey(scene.DisplayName));
                Assert.That(preview, Is.Not.Null, scene.DisplayName);
                Assert.That(preview.width, Is.EqualTo(320), scene.DisplayName);
                Assert.That(preview.height, Is.EqualTo(200), scene.DisplayName);
            }
        }

        [Test]
        public void VisualCatalog_MatchesContractNames()
        {
            VisualBase[] visuals = VisualCatalog.CreateAll();
            Assert.That(visuals.Length, Is.EqualTo(VisualCatalogContract.Count));
            for (int i = 0; i < visuals.Length; i++)
            {
                Assert.That(visuals[i], Is.Not.Null);
                Assert.That(visuals[i].Name, Is.EqualTo(VisualCatalogContract.DisplayName(i)));
            }
        }

        [Test]
        public void ExpansionVisuals_BuildAndTick()
        {
            Shader shader = Shader.Find("Unlit/Color");
            Assert.That(shader, Is.Not.Null, "Unlit/Color is required for the chandelier materials");
            var material = new Material(shader);
            var context = new VisualContext { BarMaterial = material, TexturedMaterial = material, BandCount = 48 };
            var features = new AudioFeatures(48);
            for (int i = 0; i < features.BandCount; i++) features.Bands[i] = (i % 5) / 5f;
            features.Waveform[0] = 0.4f;
            features.Waveform[10] = -0.3f;
            features.Loudness = 0.6f;
            features.Bass = 0.7f;
            features.Mid = 0.4f;
            features.Treble = 0.5f;
            features.Centroid = 0.45f;
            features.Pulse = 0.3f;
            features.Beat = true;
            features.BeatStrength = 0.8f;
            features.Time = 0.2f;
            Palette palette = Palette.Presets()[0];

            VisualBase[] visuals = VisualCatalog.CreateAll();
            for (int i = VisualCatalogContract.CrystalDrops; i <= VisualCatalogContract.ChromaFlower; i++)
            {
                var root = new GameObject(visuals[i].Name);
                visuals[i].Build(root.transform, context);
                visuals[i].Tick(features, palette, 0.016f);
                features.Beat = false;
                visuals[i].Tick(features, palette, 0.016f);
                Assert.That(root.transform.childCount, Is.GreaterThan(0), visuals[i].Name);
                visuals[i].Teardown();
                Object.DestroyImmediate(root);
            }

            Object.DestroyImmediate(material);
        }
    }
}

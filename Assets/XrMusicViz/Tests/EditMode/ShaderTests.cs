using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace XrMusicViz.Tests
{
    public sealed class ShaderTests
    {
        /// <summary>The project's own shaders ship from Resources; one that fails to compile draws nothing.</summary>
        [Test]
        public void ShadersInResources_CompileWithoutErrors()
        {
            string[] guids = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/XrMusicViz/Resources" });
            Assert.That(guids.Length, Is.GreaterThan(0));

            var broken = new List<string>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null)
                {
                    broken.Add(path + ": did not load");
                }
                else if (ShaderUtil.ShaderHasError(shader))
                {
                    broken.Add(path + ": " + string.Join(" | ", ShaderUtil.GetShaderMessages(shader).Select(m => m.message)));
                }
            }

            Assert.That(broken, Is.Empty, string.Join("\n", broken));
        }
    }
}

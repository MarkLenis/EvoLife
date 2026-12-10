using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using EvoLife.Common;
using EvoLife.Environment;

namespace EvoLife.Presentation
{
    /// <summary>Small world-space biome and water labels used only by the overview chapter.</summary>
    public sealed class BiomeWorldLabels : MonoBehaviour
    {
        Transform labelRoot;
        bool built;

        public void Build(IReadOnlyList<WaterSiteSpec> waterSites = null)
        {
            if (built || Application.isBatchMode) return;
            labelRoot = new GameObject("ShowcaseBiomeLabels").transform;
            labelRoot.SetParent(transform, false);
            Create("GRASSLAND", Vector3.zero + Vector3.up * 1.2f, new Color(0.7f, 1f, 0.64f));
            Create("FOREST", DemoBiomeLayout.ForestCenter + Vector3.up * 3f, new Color(0.48f, 0.92f, 0.62f));
            Create("WETLAND", DemoBiomeLayout.WetlandCenter + Vector3.up * 2f, new Color(0.45f, 0.86f, 1f));
            Create("ROCKY", DemoBiomeLayout.RockyCenter + Vector3.up * 3f, new Color(0.92f, 0.78f, 0.54f));
            var waters = waterSites ?? EcosystemWorldLayout.WaterSites;
            for (var i = 0; i < waters.Count; i++)
                Create("WATER", waters[i].Position + Vector3.up * 1.2f, new Color(0.45f, 0.78f, 1f), 0.7f);
            built = true;
        }

        public void SetVisible(bool visible)
        {
            Build();
            if (labelRoot != null) labelRoot.gameObject.SetActive(visible);
        }

        void LateUpdate()
        {
            if (labelRoot == null || !labelRoot.gameObject.activeSelf || Camera.main == null) return;
            for (var i = 0; i < labelRoot.childCount; i++)
            {
                var child = labelRoot.GetChild(i);
                child.rotation = Quaternion.LookRotation(child.position - Camera.main.transform.position, Vector3.up);
            }
        }

        void Create(string text, Vector3 position, Color color, float scale = 1f)
        {
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(labelRoot, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * (0.009f * scale);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(260f, 54f);
            var background = go.AddComponent<Image>();
            background.color = new Color(0.025f, 0.04f, 0.05f, 0.48f);
            var labelGo = new GameObject("Text");
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = labelGo.AddComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero; labelRect.offsetMax = Vector2.zero;
            var label = labelGo.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text; label.fontSize = 24; label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            var muted = color;
            muted.a = 0.72f;
            label.color = muted;
        }
    }
}

using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Casino
{
    [DisallowMultipleComponent]
    public sealed class CasinoBootstrap : MonoBehaviour
    {
        private PanelSettings panel;
        private FontAsset font;
        private CasinoController controller;

        private void Awake()
        {
            Application.targetFrameRate = 60;

            Camera camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(11, 22, 19, 255);
            camera.cullingMask = 0;

            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("CasinoTheme");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1440, 900);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;

            GameObject ui = new GameObject("Casino UI");
            ui.SetActive(false);
            ui.transform.SetParent(transform, false);
            UIDocument document = ui.AddComponent<UIDocument>();
            document.panelSettings = panel;
            ui.SetActive(true);

            Font sourceFont = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
            if (sourceFont != null)
            {
                font = FontAsset.CreateFontAsset(sourceFont);
                document.rootVisualElement.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
            }

            // The document is rendered above the camera, with UI Toolkit's built-in input system.
            controller = new CasinoController(this, Application.persistentDataPath);
            controller.ApplyDisplayPreferences();
            CasinoView view = new CasinoView(document.rootVisualElement, controller);
            controller.Changed += view.Render;
            view.Render();
            controller.StartFloor();
            Debug.Log($"Casino {CasinoController.Version} floor ready: {controller.Floor.Tables.Count} tables, {controller.Floor.Patrons.Count} guests.");
        }

        private void OnDestroy()
        {
            controller?.Dispose();
            if (panel != null)
                Destroy(panel);
            if (font != null)
                Destroy(font);
        }
    }
}

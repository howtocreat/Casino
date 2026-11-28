using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Casino
{
    [DisallowMultipleComponent]
    public sealed class CasinoBootstrap : MonoBehaviour
    {
        public static readonly Vector2Int ReferenceResolution = new Vector2Int(1440, 900);

        private PanelSettings panel;
        private FontAsset font;
        private CasinoController controller;
        private CasinoView view;

        internal static void ConfigurePanel(PanelSettings target)
        {
            target.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            target.referenceResolution = ReferenceResolution;
            target.screenMatchMode = PanelScreenMatchMode.Expand;
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;

            Camera camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(11, 22, 19, 255);
            camera.cullingMask = 0;

            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("CasinoTheme");
            ConfigurePanel(panel);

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
            view = new CasinoView(document.rootVisualElement, controller);
            view.Render();
            controller.StartFloor();
            Debug.Log($"Casino {CasinoController.Version} floor ready: {controller.Floor.Tables.Count} tables, {controller.Floor.Patrons.Count} guests.");
        }

        private void LateUpdate() => controller?.SyncFullscreenState();

        private void OnDestroy()
        {
            view?.Dispose();
            controller?.Dispose();
            if (panel != null)
                Destroy(panel);
            if (font != null)
                Destroy(font);
        }
    }
}

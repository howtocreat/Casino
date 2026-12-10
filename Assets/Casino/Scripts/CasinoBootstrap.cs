using System;
using System.Collections;
using System.Linq;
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
        private CasinoMenu menu;
        private bool testWindow;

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
            camera.backgroundColor = new Color32(8, 18, 14, 255);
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

            StyleSheet casinoStyles = Resources.Load<StyleSheet>("Casino");
            if (casinoStyles != null)
                document.rootVisualElement.styleSheets.Add(casinoStyles);
            document.rootVisualElement.AddToClassList("casino");

            Font sourceFont = Resources.Load<Font>("Fonts/NotoSansCJKsc-Regular");
            if (sourceFont != null)
            {
                font = FontAsset.CreateFontAsset(sourceFont);
                document.rootVisualElement.style.unityFontDefinition = FontDefinition.FromSDFFont(font);
            }

            // The document is rendered above the camera, with UI Toolkit's built-in input system.
            string[] arguments = System.Environment.GetCommandLineArgs();
            string smoke = CasinoMenu.SmokeMode(arguments);
            string savePath = smoke == null ? Application.persistentDataPath : CasinoMenu.SmokeSavePath(arguments);
            string soloSavePath = smoke?.StartsWith("lan-", StringComparison.Ordinal) == true
                ? System.IO.Path.Combine(savePath, "Solo-" + PartyProfileStore.SlotFromArguments(arguments)) : savePath;
            controller = new CasinoController(this, soloSavePath);
            testWindow = ReadTestWindow(arguments, out RectInt window) && Application.platform == RuntimePlatform.WindowsPlayer;
            if (testWindow)
                StartCoroutine(PlaceTestWindow(window));
            else
                controller.ApplyDisplayPreferences();
            menu = new CasinoMenu(document.rootVisualElement, controller, savePath, arguments);
            controller.StartFloor();
            Debug.Log($"Casino {CasinoController.Version} main menu ready.");
            if (smoke != null)
                StartCoroutine(menu.RunLaunchSmoke(smoke));
        }

        private void Update() => menu?.Tick(Time.realtimeSinceStartupAsDouble);

        private void LateUpdate()
        {
            int width = menu?.UsesLanLayout == true
                ? Mathf.Clamp(Screen.width, 880, ReferenceResolution.x) : ReferenceResolution.x;
            if (panel.referenceResolution.x != width)
                panel.referenceResolution = new Vector2Int(width, ReferenceResolution.y);
            if (!testWindow)
                controller?.SyncFullscreenState();
        }

        private static bool ReadTestWindow(string[] args, out RectInt window)
        {
            window = default;
            int index = Array.IndexOf(args, "-casino-window");
            if (index < 0 || index + 1 >= args.Length)
                return false;
            string[] fields = args[index + 1].Split(',');
            if (fields.Length != 4 || !fields.All(field => int.TryParse(field, out _)))
                return false;
            int[] values = fields.Select(int.Parse).ToArray();
            window = new RectInt(values[0], values[1], values[2], values[3]);
            return window.width >= 300 && window.height >= 300;
        }

        private static IEnumerator PlaceTestWindow(RectInt window)
        {
            Screen.SetResolution(window.width, window.height, FullScreenMode.Windowed);
            yield return new WaitForEndOfFrame();
            DisplayInfo display = Screen.mainWindowDisplayInfo;
            yield return Screen.MoveMainWindowTo(in display, window.position);
            Debug.Log($"Casino test window placed: {Screen.mainWindowPosition}, {Screen.width} x {Screen.height}, {Screen.fullScreenMode}");
        }

        private void OnDestroy()
        {
            controller?.Sequencer?.FlushCurrentAndSettle(notifyVisual: false);
            menu?.Dispose();
            controller?.Dispose();
            if (panel != null)
                Destroy(panel);
            if (font != null)
                Destroy(font);
        }
    }
}

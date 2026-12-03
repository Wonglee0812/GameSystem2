using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using PokerTD.UI;

namespace PokerTD.EditorTools
{
    /// <summary>
    /// Playtest build (Wong, 2026-11-25): makes Scenes/PokerTD_Menu.unity (ink background of the game, title,
    /// PLAY, QUIT, version line), adds a version line to the HUD of PokerTD.unity, and puts the two scenes at
    /// the top of the build list (menu first). The other games' scenes stay in the list but are switched off;
    /// switch them on again in File > Build Profiles when you build those games.
    /// </summary>
    public static class PokerTDMenuBuilder
    {
        const string Root = "Assets/Progression/";
        const string Res = Root + "Art/Resources/";
        const string MenuPath = Root + "Scenes/PokerTD_Menu.unity";
        const string GamePath = Root + "Scenes/PokerTD.unity";

        [MenuItem("Poker TD/Build Menu Scene (playtest build)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // read the camera and the ink background from the game scene
            var game = EditorSceneManager.OpenScene(GamePath, OpenSceneMode.Single);
            var gameCam = Camera.main;
            var ink = GameObject.Find("InkBackground");
            Vector3 camPos = gameCam.transform.position; Quaternion camRot = gameCam.transform.rotation;
            float fov = gameCam.fieldOfView; Color bg = gameCam.backgroundColor;
            Vector3 inkPos = ink.transform.position; Quaternion inkRot = ink.transform.rotation; Vector3 inkScale = ink.transform.localScale;
            var inkMesh = ink.GetComponent<MeshFilter>().sharedMesh; var inkMat = ink.GetComponent<MeshRenderer>().sharedMaterial;
            AddVersion(GameObject.Find("HUD").transform, new Vector2(18f, 6f), 18f);
            EditorSceneManager.MarkSceneDirty(game);
            EditorSceneManager.SaveScene(game);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.transform.SetPositionAndRotation(camPos, camRot);
            cam.fieldOfView = fov; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg;
            var inkGo = new GameObject("InkBackground", typeof(MeshFilter), typeof(MeshRenderer));
            inkGo.transform.SetPositionAndRotation(inkPos, inkRot); inkGo.transform.localScale = inkScale;
            inkGo.GetComponent<MeshFilter>().sharedMesh = inkMesh;
            inkGo.GetComponent<MeshRenderer>().sharedMaterial = inkMat;

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvasGo = new GameObject("Menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 0.5f;
            var menu = canvasGo.AddComponent<MainMenu>();

            var title = Text(canvasGo.transform, "Title", "Action Comics Black SDF", 150f, new Color(1f, 0.78f, 0.25f));
            title.text = "POKER\n<size=62%>TOWER DEFENSE</size>";
            title.lineSpacing = 12f;   // -18 made the two lines overlap
            title.enableAutoSizing = true; title.fontSizeMin = 60f; title.fontSizeMax = 150f;
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1500f, 380f));
            menu.title = title;

            menu.play = Button(canvasGo.transform, "Play", "PLAY", new Vector2(0f, -110f), new Vector2(340f, 110f));
            menu.quit = Button(canvasGo.transform, "Quit", "QUIT", new Vector2(0f, -250f), new Vector2(260f, 86f));

            AddVersion(canvasGo.transform, new Vector2(18f, 6f), 22f);

            EditorSceneManager.SaveScene(scene, MenuPath);

            // build list: menu, game first; the rest off
            var list = EditorBuildSettings.scenes.Where(s => s.path != MenuPath && s.path != GamePath)
                       .Select(s => new EditorBuildSettingsScene(s.path, false)).ToList();
            list.Insert(0, new EditorBuildSettingsScene(GamePath, true));
            list.Insert(0, new EditorBuildSettingsScene(MenuPath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("Poker TD: menu scene built (" + MenuPath + "). Build list: PokerTD_Menu, PokerTD on; other scenes off.");
        }

        static void AddVersion(Transform canvas, Vector2 pos, float size)
        {
            var have = canvas.Find("Version");
            if (have != null) Object.DestroyImmediate(have.gameObject);
            var t = Text(canvas, "Version", "Super Chips SDF", size, new Color(0.98f, 0.93f, 0.82f, 0.7f));
            t.alignment = TextAlignmentOptions.BottomLeft;
            Place(t.rectTransform, Vector2.zero, pos, new Vector2(600f, 40f));
            t.rectTransform.pivot = Vector2.zero;
            t.rectTransform.anchoredPosition = pos;
            t.text = "Poker TD v" + PlayerSettings.bundleVersion + "  ·  playtest";
            t.gameObject.AddComponent<VersionLabel>();
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
        }

        static Button Button(Transform parent, string name, string label, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), pos, size);
            go.GetComponent<Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Res + "UI/Button9.png");
            go.GetComponent<Image>().type = Image.Type.Sliced;
            var t = Text(go.transform, "Label", "Action Comics Black SDF", 40f, Color.white);
            t.text = label;
            var rt = t.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return go.GetComponent<Button>();
        }

        static TextMeshProUGUI Text(Transform parent, string name, string font, float size, Color color)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(parent, false);
            t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Res + "Fonts/" + font + ".asset");
            var outline = AssetDatabase.LoadAssetAtPath<Material>(Res + "Fonts/" + font + " Outline.mat");
            if (outline != null) t.fontSharedMaterial = outline;
            t.fontSize = size; t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}

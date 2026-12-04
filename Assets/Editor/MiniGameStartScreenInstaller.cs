using System.Linq;
using GE.MiniGames;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 기존 씬을 저장하지 않고 00만 생성합니다. 일반 미니게임과 동일한 카메라 합성/공통 입력 구조를 사용합니다.
public static class MiniGameStartScreenInstaller
{
    [MenuItem("Tools/Mini Games/Create start screen 00")]
    public static void Install()
    {
        const string path = "Assets/Scenes/MiniGame00.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) return;
        var previous = SceneManager.GetActiveScene();
        var template = EditorSceneManager.OpenScene("Assets/Scenes/MiniGame01.unity", OpenSceneMode.Additive);
        var sourceCamera = template.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Camera>(true)).First();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var camera = Object.Instantiate(sourceCamera);
        camera.name = "MiniGame Camera";
        camera.transform.SetParent(null);
        camera.transform.position = new Vector3(0, 0, -10);
        camera.rect = new Rect(0, 0, 1, 1);
        camera.backgroundColor = new Color(.025f, .045f, .07f);
        EditorSceneManager.CloseScene(template, true);
        var root = new GameObject("MiniGame00 - Start screen");
        var game = root.AddComponent<MiniGameStartScreen>();
        var input = root.AddComponent<MiniGameTestUI>();
        input.Configure(game, null, null, null, null, "");
        var surface = Rect("Start screen Canvas", root.transform, Vector2.zero, Vector2.zero);
        var canvas = surface.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 5;
        canvas.sortingOrder = 10;
        var scaler = surface.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 720); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        surface.gameObject.AddComponent<GraphicRaycaster>();
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MiniGames/Fonts/Galmuri/Galmuri11 SDF.asset");
        Label("Title", surface, font, "엄마 몰래 미니게임 18!", new Vector2(0, 160), new Vector2(880, 100), 54);
        Label("Controls", surface, font, "Shift로 게임 숨기기\nTab으로 게임 멈추기\nR로 게임 시작하기", new Vector2(0, -10), new Vector2(800, 180), 32);
        var buttonRect = Rect("Start game", surface, new Vector2(0, -200), new Vector2(420, 80));
        var background = buttonRect.gameObject.AddComponent<Image>(); background.color = new Color(.12f, .4f, .4f);
        var button = buttonRect.gameObject.AddComponent<Button>(); button.targetGraphic = background;
        UnityEventTools.AddPersistentListener(button.onClick, game.StartGame);
        Label("Label", buttonRect, font, "게임 시작하기", Vector2.zero, new Vector2(400, 70), 36);
        // 단독 미리보기에는 로컬 EventSystem을 두고 MainGame의 기존 로더가 Additive 중복 입력을 비활성화합니다.
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        EditorSceneManager.SaveScene(scene, path);
        var builds = EditorBuildSettings.scenes.ToList();
        builds.Add(new EditorBuildSettingsScene(path, true)); EditorBuildSettings.scenes = builds.ToArray();
        EditorSceneManager.CloseScene(scene, true);
        if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        Debug.Log("MINIGAME00_INSTALLED");
    }

    // 중앙 고정 좌표는 기존 미니게임의 960x720 기준을 따르며 작은 화면에서는 CanvasScaler가 함께 축소합니다.
    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.gameObject.layer = 5;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
    }
    private static void Label(string name, Transform parent, TMP_FontAsset font, string text, Vector2 position, Vector2 size, int fontSize)
    {
        var label = Rect(name, parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.text = text; label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.enableAutoSizing = true; label.fontSizeMin = 20; label.fontSizeMax = fontSize;
        label.color = new Color(.85f, 1f, .95f);
    }
}


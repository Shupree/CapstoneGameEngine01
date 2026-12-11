using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// MainGame의 기존 개발자 캔버스 안에서만 버튼을 배치합니다. 이벤트와 미니게임 구현은 변경하지 않습니다.
public static class DeveloperToolsLayoutInstaller
{
    [MenuItem("Tools/Main Game/Organize Developer Tools")]
    public static void Apply()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainGame.unity");
        var tools = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MainGameDeveloperTools>(true)).Single();
        var so = new SerializedObject(tools);
        var panel = ((GameObject)so.FindProperty("toolsPanel").objectReferenceValue).GetComponent<RectTransform>();
        Place(panel, 24, -78, 1120, 600);
        var background = panel.GetComponent<Image>() ?? panel.gameObject.AddComponent<Image>();
        background.color = new Color(.035f, .05f, .075f, .96f);
        // 이전 패널의 고정 크기 배경이 새 영역을 가리지 않도록 루트 배경으로 통일합니다.
        var legacyBackground = panel.Find("Image");
        if (legacyBackground != null) legacyBackground.gameObject.SetActive(false);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MiniGames/Fonts/Galmuri/Galmuri11 SDF.asset");
        var games = Group(panel, "MiniGames - 미니게임", 20, -70, 690, 500);
        var events = Group(panel, "VisitEvents - 방문 이벤트", 740, -70, 360, 500);
        var oldButtons = new[] { "snakeButton", "flappyButton", "sortingButton", "dinoButton" }
            .Select(f => (Button)so.FindProperty(f).objectReferenceValue).ToArray();
        // 버튼의 이름은 실제 게임 화면과 맞추고 씬 번호 및 실행 경로는 유지합니다.
        string[] names = { "스네이크", "물고기 헤엄치기", "장난감 분류", "장애물 달리기", "길 건너기", "날치 잡기", "폭탄 해체", "방향 입력", "128 합치기",
            "중심 잡기", "낚시", "안전지대", "야구", "박스 쌓기", "토마토 받기", "강풍 버티기", "파리 잡기", "밝은 칸 찾기" };
        var list = so.FindProperty("miniGameShortcuts"); list.arraySize = 18;
        for (int i = 0; i < 18; i++)
        {
            string sceneName = $"MiniGame{i + 1:00}";
            var existing = games.Find(sceneName);
            var button = i < 4 ? oldButtons[i] : existing != null ? existing.GetComponent<Button>()
                : Object.Instantiate(oldButtons[0], games);
            button.name = sceneName; button.transform.SetParent(games, false);
            Place((RectTransform)button.transform, (i % 3) * 230, -45 - (i / 3) * 65, 220, 48);
            SetLabel(button.GetComponent<TMP_Text>(), font, $"{i + 1:00}  {names[i]}", 23);
            // 복제된 버튼의 이전 이벤트를 제거하고 정확히 하나의 씬 이름만 저장합니다.
            while (button.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(button.onClick, 0);
            UnityEventTools.AddStringPersistentListener(button.onClick, tools.OpenMiniGame, sceneName);
            var item = list.GetArrayElementAtIndex(i);
            item.FindPropertyRelative("button").objectReferenceValue = button;
            item.FindPropertyRelative("sceneName").stringValue = sceneName;
        }
        var shortcuts = so.FindProperty("eventShortcuts");
        var next = (Button)so.FindProperty("nextEventButton").objectReferenceValue;
        next.transform.SetParent(events, false); Place((RectTransform)next.transform, 0, -45, 350, 38);
        SetLabel(next.GetComponent<TMP_Text>(), font, "랜덤 이벤트 즉시 실행", 23);
        for (int i = 0; i < shortcuts.arraySize; i++)
        {
            var button = (Button)shortcuts.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue;
            button.transform.SetParent(events, false);
            Place((RectTransform)button.transform, 0, -91 - i * 44, 350, 38);
            SetLabel(button.GetComponent<TMP_Text>(), font, button.GetComponent<TMP_Text>().text, 22);
        }
        // 기존 상단 안내 문구를 정돈하고 두 영역은 하이어라키에서도 별도 부모 아래에 둡니다.
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            if (label.transform.parent == panel && label.GetComponent<Button>() == null)
            { label.gameObject.SetActive(false); }
        Heading(panel, "Panel heading", font, "개발자 도구", 20, -14, 600);
        Heading(games, "Heading", font, "미니게임 · 18종", 0, 0, 690);
        Heading(events, "Heading", font, "방문 이벤트 · 지정 실행", 0, 0, 360);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("DEVELOPER_TOOLS_READY: 18 mini games / 9 events + random.");
    }

    // 고정된 기준 해상도 안에 버튼을 배치해 스크롤 없이 모든 항목을 비교할 수 있게 합니다.
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
        rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
        rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
    }
    private static RectTransform Group(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = parent.Find(name) as RectTransform;
        if (rect == null) { rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false); }
        Place(rect, x, y, width, height); return rect;
    }
    private static void SetLabel(TMP_Text label, TMP_FontAsset font, string text, int size)
    {
        label.font = font; label.fontSharedMaterial = font.material; label.text = text;
        label.fontSize = size; label.enableAutoSizing = true; label.fontSizeMin = 16; label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.MidlineLeft;
    }
    private static void Heading(Transform parent, string name, TMP_FontAsset font, string text, float x, float y, float width)
    {
        var rect = Group(parent, name, x, y, width, 36); rect.gameObject.SetActive(true);
        var label = rect.GetComponent<TextMeshProUGUI>() ?? rect.gameObject.AddComponent<TextMeshProUGUI>();
        SetLabel(label, font, text, 25); label.color = new Color(.4f, .9f, .85f); label.raycastTarget = false;
    }
}

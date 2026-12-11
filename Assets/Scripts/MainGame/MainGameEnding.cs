using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// ALL CLEAR 캔버스의 높이 750 기준 좌표를 그대로 씁니다. 검은 배경은 고정하고 기록과 홈 버튼만 함께 이동합니다.
public sealed class MainGameEnding : MonoBehaviour
{
    private const float FirstRowY = 436f;
    private const float RowSpacing = 46f;
    private const float ButtonHeight = 60f;
    private const float BottomPadding = 38f;
    private static readonly Color Gold = new Color32(255, 214, 105, 255);
    private static readonly Color Muted = new Color32(170, 185, 208, 255);
    private RectTransform content;
    private TMP_FontAsset font;
    private float manualScrollLimit;
    private float heldSeconds;

    // 축하 화면에서 넘어온 뒤 단 한 번만 실제 플레이 일수에 맞게 행을 구성합니다.
    public static MainGameEnding Show(Transform parent, MainGameRunRecord run, TMP_FontAsset font,
        IReadOnlyList<Texture> numbers, UnityAction returnHome)
    {
        float lastRowY = FirstRowY + (run.Days.Count - 1) * RowSpacing;
        float buttonY = Mathf.Max(652f, lastRowY + 94f);
        var root = Rect(parent, "EndingRecords", 0, 0, 960, buttonY + ButtonHeight / 2 + BottomPadding);
        root.pivot = new Vector2(.5f, 1);
        var view = root.gameObject.AddComponent<MainGameEnding>();
        view.content = root;
        view.font = font;
        view.BuildRecords(run, numbers);
        view.AddHomeButton(buttonY, returnHome);
        return view;
    }

    // 검은 페이드가 완전히 걷힌 시점부터 최초 5초를 보장합니다.
    public void BeginScroll() => StartCoroutine(ScrollIfNeeded());

    private void BuildRecords(MainGameRunRecord run, IReadOnlyList<Texture> numbers)
    {
        Label("TimeTitle", "총 클리어 시간", 0, 62, 350, 24, Gold);
        DrawTime(run.TotalSeconds, numbers);
        Label("ClearDay", $"{run.Days[run.Days.Count - 1].Day}일차 클리어", 0, 261, 680, 36, Color.white);
        Label("Difficulty", $"난이도  {MainGameDifficultySession.DisplayName(run.Difficulty)}", 0, 309, 500, 24, Gold);

        // 실제 게임 이름과 무작위 플레이 순번을 구분합니다. 첫 게임에 들어가기 전 발각된 날에는 순번을 생략합니다.
        Row("Header", 374, "일차", "순서", "미니게임", "경과 시간", "결과", 20, Muted);
        var line = Rect(content, "Divider", 0, 401, 912, 2).gameObject.AddComponent<Image>();
        line.color = new Color32(67, 76, 92, 255);
        line.raycastTarget = false;
        for (int i = 0; i < run.Days.Count; i++)
        {
            var day = run.Days[i];
            bool hasGame = !string.IsNullOrWhiteSpace(day.MiniGameTitle);
            Row($"Day{day.Day}", FirstRowY + i * RowSpacing, $"{day.Day}일차",
                hasGame ? $"{day.Stage}번째" : "-", hasGame ? day.MiniGameTitle : "시작 대기",
                $"{day.Seconds / 60:00}분 {day.Seconds % 60:00}초", day.Cleared ? "클리어" : day.FailureReason,
                21, day.Cleared ? Gold : Color.white);
        }
    }

    // Common의 3×5 숫자를 동일 배율로 확대합니다. 분이 100을 넘겨도 잘리지 않게 전체 폭으로 중앙을 다시 잡습니다.
    private void DrawTime(long seconds, IReadOnlyList<Texture> numbers)
    {
        string value = $"{seconds / 60:00}:{seconds % 60:00}";
        int width = (value.Length - 1) * 4 + 1;
        float unit = Mathf.Min(22, Mathf.FloorToInt(700f / width));
        float x = -width * unit / 2;
        const float y = 154f;
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == ':')
            {
                // 분과 초 사이의 두 점은 숫자의 한 픽셀 크기와 맞춥니다.
                for (int dot = -1; dot <= 1; dot += 2)
                    Rect(content, $"Colon{dot}", x + unit / 2, y + dot * unit, unit, unit)
                        .gameObject.AddComponent<Image>().raycastTarget = false;
                x += 2 * unit;
                continue;
            }
            var digit = Rect(content, $"Digit{i}", x + 1.5f * unit, y, 3 * unit, 5 * unit)
                .gameObject.AddComponent<RawImage>();
            digit.texture = numbers[value[i] - '0'];
            digit.raycastTarget = false;
            x += 4 * unit;
        }
    }

    private void Row(string name, float y, string day, string stage, string title, string time, string result, float size, Color color)
    {
        // 4:3에서도 양쪽에 여백을 남겨 긴 실패 문구가 화면 끝에 닿지 않게 합니다.
        Label(name + "Date", day, -408, y, 96, size, color);
        Label(name + "Stage", stage, -310, y, 88, size, color);
        Label(name + "Title", title, -175, y, 176, size, color);
        Label(name + "Time", time, -10, y, 148, size, color);
        Label(name + "Result", result, 265, y, 382, size, color);
    }

    // 실제 클릭 영역과 글자를 함께 이동시키고 화면 하단에 도착한 뒤에는 계속 선택할 수 있게 둡니다.
    private void AddHomeButton(float y, UnityAction returnHome)
    {
        var rect = Rect(content, "HomeButton", 0, y, 212, ButtonHeight);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Gold;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(returnHome);
        Label("HomeLabel", "홈으로", 0, ButtonHeight / 2, 212, 26, Color.black, rect);
    }

    // 한 화면에 들어오면 대기 없이 그대로 둡니다. 넘칠 때만 5초 뒤 초당 한 행 속도로 마지막 여백까지 올립니다.
    private IEnumerator ScrollIfNeeded()
    {
        yield return null;
        float viewportHeight = ((RectTransform)content.parent).rect.height;
        float scrollDistance = content.rect.height - viewportHeight;
        // 아래쪽 여백만 잘리는 경우에는 홈 버튼까지 이미 보여서 이동할 필요가 없습니다.
        if (scrollDistance <= BottomPadding) yield break;
        yield return new WaitForSecondsRealtime(5f);
        float offset = 0;
        while (offset < scrollDistance)
        {
            offset = Mathf.Min(scrollDistance, offset + Time.unscaledDeltaTime * RowSpacing);
            content.anchoredPosition = Vector2.up * offset;
            yield return null;
        }
        // 자동 재생이 끝나야 수동 이동 범위가 생깁니다. 짧은 기록은 계속 고정합니다.
        manualScrollLimit = scrollDistance;
    }

    // 키·휠·드래그 모두 현재 본문 위치에서 이동하고 처음과 마지막 행 밖으로는 나가지 않습니다.
    public void ScrollBy(float distance)
    {
        if (manualScrollLimit <= 0f) return;
        content.anchoredPosition = Vector2.up * Mathf.Clamp(content.anchoredPosition.y + distance, 0f, manualScrollLimit);
    }

    private void Update()
    {
        if (manualScrollLimit <= 0f) return;
        float wheel = Mouse.current?.scroll.ReadValue().y ?? 0f;
        if (wheel != 0) ScrollBy(-Mathf.Clamp(wheel, -3f, 3f) * RowSpacing);

        // 짧게 누르면 한 줄, 계속 누르면 초당 여섯 줄씩 이동합니다. 게임 시간 배율과는 독립적입니다.
        var keys = Keyboard.current;
        int direction = keys == null ? 0 : (keys.sKey.isPressed ? 1 : 0) - (keys.wKey.isPressed ? 1 : 0);
        if (direction == 0) { heldSeconds = 0; return; }
        if (keys.wKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame)
        {
            heldSeconds = 0;
            ScrollBy(direction * RowSpacing);
        }
        heldSeconds += Time.unscaledDeltaTime;
        if (heldSeconds > .25f) ScrollBy(direction * RowSpacing * 6f * Time.unscaledDeltaTime);
    }

    // 안내 글씨는 씬에 연결된 둥근모 폰트를 공유하며 클릭은 버튼 배경만 받습니다.
    private void Label(string name, string text, float x, float y, float width, float size, Color color, Transform parent = null)
    {
        var rect = Rect(parent == null ? content : parent, name, x, y, width, size * 1.5f);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = size;
        // 문구가 긴 실패 사유도 인접 열을 가리지 않도록 필요한 경우에만 글자 크기를 줄입니다.
        label.fontSizeMax = size;
        label.fontSizeMin = 15f;
        label.enableAutoSizing = true;
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = color;
        label.raycastTarget = false;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }
}

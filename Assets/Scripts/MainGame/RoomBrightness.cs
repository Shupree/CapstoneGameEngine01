using UnityEngine;

// 로비 미리보기와 본게임은 40%에서 같은 달빛과 주변광을 사용합니다. 로비 재생성 시 TitleScreenBuilder가 본게임 값을 복사합니다.
[DisallowMultipleComponent, RequireComponent(typeof(Light))]
public sealed class RoomBrightness : MonoBehaviour
{
    public const string PreferenceKey = "Settings.Brightness";
    public const float DefaultValue = 0.4f;
    public static float SavedValue => Mathf.Clamp01(PlayerPrefs.GetFloat(PreferenceKey, DefaultValue));

    private Light moon;
    private float intensity;
    private Color sky, equator, ground;

    private void Awake()
    {
        // 다음 일차로 넘어가거나 본게임부터 실행해도 새로 로드한 씬의 원본에 저장된 배율을 한 번만 적용합니다.
        moon = GetComponent<Light>();
        intensity = moon.intensity;
        sky = RenderSettings.ambientSkyColor;
        equator = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;
        Apply(SavedValue);
    }

    // 로비에서 드래그할 때도 직전 결과에 배율을 누적하지 않습니다. 게임기와 등장 연출용 조명은 각 연출이 제어합니다.
    public void Apply(float value)
    {
        float scale = Mathf.Clamp01(value) / DefaultValue;
        moon.intensity = intensity * scale;
        var tint = new Color(scale, scale, scale, 1f);
        RenderSettings.ambientSkyColor = sky * tint;
        RenderSettings.ambientEquatorColor = equator * tint;
        RenderSettings.ambientGroundColor = ground * tint;
    }
}

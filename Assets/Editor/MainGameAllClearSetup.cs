using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

// 게임기 안의 축하 화면을 미리 배치합니다. 전체 화면 기록은 엔딩 진입 시 실제 일차 수에 맞춰 구성합니다.
public static class MainGameAllClearSetup
{
    [MenuItem("Tools/Art/Configure All Clear Ending")]
    public static void Install()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 엔딩을 배치합니다.");
        var manager = UnityEngine.Object.FindFirstObjectByType<MiniGameManager>();
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName("MainGame");
        if (manager == null || !scene.IsValid()) throw new InvalidOperationException("MainGame을 먼저 열어 주세요.");
        var existing = GameObject.Find("AllClearCanvas");
        var root = existing != null ? existing : new GameObject("AllClearCanvas", typeof(RectTransform));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        // 실행 시 마지막 미니게임 카메라를 연결합니다. Overlay로 두면 게임기 바깥의 방까지 가리므로 카메라 모드를 저장합니다.
        var canvas = Component<Canvas>(root); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.planeDistance = 1; canvas.sortingOrder = 30000;
        var scaler = Component<UnityEngine.UI.CanvasScaler>(root); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1000,750); scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = 1;
        Component<UnityEngine.UI.GraphicRaycaster>(root);
        var controller = Component<MainGameAllClear>(root);
        // 이전 전체 화면 암전용 오브젝트만 제거하고, 기존 축하 그림·버튼은 재사용합니다.
        var oldFade = root.transform.Find("BlackFade");
        if (oldFade != null) UnityEngine.Object.DestroyImmediate(oldFade.gameObject);
        var celebration = Rect(root.transform,"Celebration"); Stretch(celebration);
        var surround = Component<UnityEngine.UI.Image>(celebration.gameObject); surround.color = Color.black; surround.raycastTarget = false;
        var pixels = Rect(celebration,"PixelArtwork"); pixels.anchorMin=pixels.anchorMax=pixels.pivot=new Vector2(0.5f,0.5f);
        pixels.sizeDelta = new Vector2(100,75); pixels.anchoredPosition=Vector2.zero; pixels.localScale=Vector3.one*10;
        Component<UnityEngine.UI.RectMask2D>(pixels.gameObject);
        var background = Rect(pixels,"Background"); Stretch(background);
        var backgroundImage = Component<UnityEngine.UI.RawImage>(background.gameObject); backgroundImage.texture=Texture("clear_background"); backgroundImage.raycastTarget=false;
        var effects = Rect(pixels,"ConfettiAndFireworks"); Stretch(effects);
        // 기존 배치에도 필수 렌더러를 보충합니다. 커스텀 Graphic의 메시가 이 컴포넌트로 출력됩니다.
        Component<CanvasRenderer>(effects.gameObject);
        var particles = Component<AllClearCelebrationGraphic>(effects.gameObject); particles.raycastTarget=false;
        string[] glyphs = { "A","L","L","C","L","E","A","R" };
        int[] xs = { 8,28,48,1,21,41,61,81 };
        var letters = new RectTransform[8];
        for (int i=0;i<8;i++)
        {
            var rect=Rect(pixels,$"Letter{i+1}_{glyphs[i]}"); rect.anchorMin=rect.anchorMax=new Vector2(0,1); rect.pivot=new Vector2(0,1);
            rect.sizeDelta=new Vector2(17,20); rect.anchoredPosition=new Vector2(xs[i],i<3?-13:-37);
            var image=Component<UnityEngine.UI.RawImage>(rect.gameObject); image.texture=Texture("clear_"+glyphs[i]); image.raycastTarget=false;
            letters[i]=rect;
        }
        var ending=Rect(pixels,"EndingButton"); ending.anchorMin=ending.anchorMax=new Vector2(0,1); ending.pivot=new Vector2(0.5f,0.5f);
        ending.sizeDelta=new Vector2(34,12); ending.anchoredPosition=new Vector2(50,-66);
        // 글자와 배경을 분리해 박스의 빈 곳도 클릭되고, 호버 시에는 배경만 밝아지게 합니다.
        var oldText=ending.GetComponent<TextMeshProUGUI>();
        if(oldText!=null) UnityEngine.Object.DestroyImmediate(oldText);
        var box=Component<UnityEngine.UI.Image>(ending.gameObject);
        box.color=Color.white; box.raycastTarget=true;
        var caption=Rect(ending,"Label"); Stretch(caption);
        var text=Component<TextMeshProUGUI>(caption.gameObject); text.text="엔딩"; text.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/MiniGames/Fonts/DungGeunMo/DungGeunMo SDF.asset");
        text.fontSize=6; text.color=Color.black; text.alignment=TextAlignmentOptions.Center; text.raycastTarget=false;
        var button=Component<UnityEngine.UI.Button>(ending.gameObject); button.targetGraphic=box;
        button.transition=UnityEngine.UI.Selectable.Transition.ColorTint;
        var colors=button.colors;
        colors.normalColor=colors.disabledColor=new Color(1f,.8f,.32f);
        colors.highlightedColor=colors.selectedColor=new Color(1f,.92f,.59f);
        colors.pressedColor=new Color(.84f,.62f,.2f);
        colors.fadeDuration=.1f; button.colors=colors;
        var navigation=button.navigation; navigation.mode=UnityEngine.UI.Navigation.Mode.None; button.navigation=navigation;
        while(button.onClick.GetPersistentEventCount()>0) UnityEventTools.RemovePersistentListener(button.onClick,0);
        UnityEventTools.AddPersistentListener(button.onClick,controller.ShowEnding);
        var audioRect=Rect(root.transform,"EndingAudio"); var audio=Component<AudioSource>(audioRect.gameObject);
        audio.playOnAwake=false; audio.loop=false; audio.spatialBlend=0; audio.volume=1;
        GameAudioSetup.ConfigureSource(audio,SoundBus.UI);
        var so=new SerializedObject(controller);
        Set(so,"miniGameManager",manager);
        Set(so,"screenCanvas",canvas); Set(so,"celebrationRoot",celebration.gameObject); Set(so,"pixelRoot",pixels);
        Set(so,"backgroundImage",backgroundImage);
        Set(so,"particles",particles); Set(so,"endingButton",button); Set(so,"celebrationAudio",audio);
        var list=so.FindProperty("letters"); list.arraySize=letters.Length;
        for(int i=0;i<letters.Length;i++) list.GetArrayElementAtIndex(i).objectReferenceValue=letters[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        ConfigureProgress(controller);
        RegisterAudio(SoundId.AllClearCelebration,"ALL CLEAR 축하음","AllClear_Celebration.wav");
        RegisterAudio(SoundId.AllClearFirework,"ALL CLEAR 폭죽","AllClear_Firework.wav");
        // 미니게임 카메라는 UI 레이어만 그립니다. 기존 Overlay 배치의 기본 레이어도 함께 이관합니다.
        foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = LayerMask.NameToLayer("UI");
        canvas.enabled=false; root.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled=false;
        celebration.gameObject.SetActive(false); ending.gameObject.SetActive(false); button.interactable=false;
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("ALL CLEAR 연출·HTML 효과음·둥근모 엔딩 버튼 배치 완료");
    }

    // 이미 조정한 엔딩 시간과 음향을 그대로 둔 채 중간 진행도만 설치할 수 있습니다.
    [MenuItem("Tools/Art/Configure Clear Progress")]
    public static void InstallProgress()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 진행도를 배치합니다.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName("MainGame");
        if (!scene.isLoaded) throw new InvalidOperationException("MainGame을 먼저 열어 주세요.");
        ConfigureProgress(UnityEngine.Object.FindFirstObjectByType<MainGameAllClear>());
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // 실행 중 UI를 생성하지 않도록 CLEAR 다섯 글자와 최대 두 자리씩의 숫자 및 슬래시를 미리 배치합니다.
    private static void ConfigureProgress(MainGameAllClear controller)
    {
        var data = new SerializedObject(controller);
        var pixels = (RectTransform)data.FindProperty("pixelRoot").objectReferenceValue;
        var manager = new SerializedObject(data.FindProperty("miniGameManager").objectReferenceValue);
        Set(manager, "clearDisplay", controller);
        manager.ApplyModifiedPropertiesWithoutUndo();
        pixels.parent.GetComponent<UnityEngine.UI.Image>().color = Color.black;
        var glyphs = data.FindProperty("progressGlyphs");
        glyphs.arraySize = 10;
        for (int i = 0; i < glyphs.arraySize; i++)
        {
            var rect = Rect(pixels, $"Progress{i:00}");
            rect.gameObject.layer = pixels.gameObject.layer;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            var image = Component<UnityEngine.UI.RawImage>(rect.gameObject);
            image.raycastTarget = false;
            if (i < 5)
                image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Art/Sprites/clear/clear_{"CLEAR"[i]}.png");
            glyphs.GetArrayElementAtIndex(i).objectReferenceValue = image;
            rect.gameObject.SetActive(false);
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // 기본 텍스처를 픽셀 그대로 사용합니다. 소스 PNG의 픽셀이나 기존 GUID는 바꾸지 않습니다.
    private static Texture2D Texture(string name)
    {
        string path="Assets/_Art/Sprites/clear/"+name+".png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.filterMode=FilterMode.Point; importer.mipmapEnabled=false; importer.wrapMode=TextureWrapMode.Clamp;
        importer.textureCompression=TextureImporterCompression.Uncompressed; importer.npotScale=TextureImporterNPOTScale.None;
        importer.alphaIsTransparency=true; importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void RegisterAudio(SoundId id,string name,string file)
    {
        var library=AssetDatabase.LoadAssetAtPath<SoundLibrary>("Assets/Resources/Audio/GameAudio.asset");
        if(library.sounds.Exists(item=>item!=null && item.id==id)) return;
        string path="Assets/Audio/SoundEffect/"+file;
        var importer=(AudioImporter)AssetImporter.GetAtPath(path);
        var settings=importer.defaultSampleSettings; settings.compressionFormat=AudioCompressionFormat.PCM;
        settings.loadType=AudioClipLoadType.DecompressOnLoad; importer.defaultSampleSettings=settings; importer.SaveAndReimport();
        var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        library.sounds.Add(new SoundLibrary.SoundEntry { id=id,name=name,clip=clip,legacyDefaultClip=clip,defaultCategory=SoundBus.UI,usage="preview.html의 축하 연출. AllClearCanvas/EndingAudio에서 재생합니다." });
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
    }

    // Unity의 누락 컴포넌트는 관리 참조가 남을 수 있으므로 ?? 대신 Unity null 비교로 생성 여부를 결정합니다.
    private static T Component<T>(GameObject go) where T:UnityEngine.Component
    {
        var component=go.GetComponent<T>();
        if(component==null) component=go.AddComponent<T>();
        return component;
    }
    private static RectTransform Rect(Transform parent,string name)
    {
        var child=parent.Find(name) as RectTransform;
        if(child==null) { child=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>(); child.SetParent(parent,false); }
        return child;
    }
    private static void Stretch(RectTransform rect) { rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one; rect.offsetMin=rect.offsetMax=Vector2.zero; }
    private static void Set(SerializedObject obj,string name,UnityEngine.Object value) => obj.FindProperty(name).objectReferenceValue=value;
}

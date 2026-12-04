using System.IO;
using System.Linq;
using GE.MiniGames;
using GE.MiniGames.Fishing;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;
// 낚시 씬 안내만 갱신하고 연타 입력 모델을 검증하는 임시 도구입니다.
[InitializeOnLoad]
public static class FishingTapVerification
{
    static FishingTapVerification()
    {
        var api=ScriptableObject.CreateInstance<TestRunnerApi>(); api.RegisterCallbacks(new Results());
        EditorApplication.delayCall += () => {
            if(!File.Exists("Temp/fishing-tap-run") || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete("Temp/fishing-tap-run");
            var previous=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/MiniGame11.unity",OpenSceneMode.Additive);
            var game=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<FishingGame>(true)).Single();
            foreach(var label in scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<TMP_Text>(true)))
            {
                if(label.text.StartsWith("Space를")) label.text=game.StartInstructions;
                else label.text=label.text.Replace("SPACE 상승 / 놓으면 하강","SPACE 연타로 상승 · 중력 하강");
            }
            game.GetComponent<MiniGameScreenUI>().startControls="SPACE 연타로 상승 · 중력 하강";
            var data=new SerializedObject(game.GetComponent<MiniGameTestUI>());
            data.FindProperty("instructions").stringValue=game.StartInstructions; data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene); EditorSceneManager.CloseScene(scene,true);
            if(previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            api.Execute(new ExecutionSettings(new Filter { testMode=TestMode.EditMode, testNames=new[]{
                "GE.MiniGames.Tests.StartBalanceFishingTests", "GE.MiniGames.Tests.RemainingHtmlTests" } }));
        };
    }
    private sealed class Results:ICallbacks
    {
        public void RunStarted(ITestAdaptor tests) { }
        public void TestStarted(ITestAdaptor test) { }
        public void TestFinished(ITestResultAdaptor result) { }
        public void RunFinished(ITestResultAdaptor result) { TestRunnerApi.SaveResultToFile(result,"Logs/Fishing-tap-edit.xml"); }
    }
}

using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 일반·돌진 방문이 같은 엄마와 문을 사용한다는 연결을 확인한 뒤, 공통 연출과 위치 마커만 미리 배치합니다.
public static class MotherDoorGapPeekSetup
{
    [MenuItem("Tools/Art/Configure Hard Door Gap Peek")]
    public static void Install()
    {
        if (Application.isPlaying) throw new InvalidOperationException("편집 모드에서만 배치합니다.");
        var director=UnityEngine.Object.FindFirstObjectByType<MainGameEventDirector>();
        var visit=UnityEngine.Object.FindFirstObjectByType<MotherDoorVisitEvent>();
        var rush=UnityEngine.Object.FindFirstObjectByType<MotherDoorRushEvent>();
        if(director==null || visit==null || rush==null) throw new InvalidOperationException("MainGame의 문 방문 두 종류가 필요합니다.");
        var basic=new SerializedObject(visit); var rapid=new SerializedObject(rush);
        var door=basic.FindProperty("door").objectReferenceValue as DoorController;
        var mother=basic.FindProperty("mother").objectReferenceValue as MotherActorController;
        if(door==null || mother==null || rapid.FindProperty("door").objectReferenceValue!=door || rapid.FindProperty("mother").objectReferenceValue!=mother)
            throw new InvalidOperationException("일반·돌진 방문이 공유하는 문과 엄마 참조를 확인해 주세요.");
        var root=director.transform.Find("DoorGapPeek");
        if(root==null) { root=new GameObject("DoorGapPeek").transform; root.SetParent(director.transform,false); }
        var helper=root.GetComponent<MotherDoorGapPeek>();
        if(helper==null) helper=root.gameObject.AddComponent<MotherDoorGapPeek>();
        var point=root.Find("PeekPoint");
        if(point==null)
        {
            point=new GameObject("PeekPoint").transform; point.SetParent(root,false);
            var outside=(Transform)basic.FindProperty("outsidePoint").objectReferenceValue;
            var look=(Transform)basic.FindProperty("playerLookTarget").objectReferenceValue;
            Vector3 width=door.transform.TransformDirection(Vector3.right); width.y=0; width.Normalize();
            Vector3 normal=outside.position-door.transform.position; normal.y=0; normal-=width*Vector3.Dot(normal,width); normal.Normalize();
            point.position=outside.position-width*0.3f-normal*0.23f;
            Vector3 facing=look.position-point.position; facing.y=0;
            point.rotation=Quaternion.LookRotation(facing)*Quaternion.Euler(20f,0,0);
        }
        var lightPoint=point.Find("FaceLight");
        if(lightPoint==null)
        {
            lightPoint=new GameObject("FaceLight").transform; lightPoint.SetParent(point,false);
            // 문틈에서 실제 얼굴이 보이도록 작은 범위만 비춥니다. 같은 모델·방의 기본 조명 설정은 바꾸지 않습니다.
            lightPoint.localPosition=new Vector3(0,2.3f,0.45f);
            lightPoint.LookAt(point.TransformPoint(new Vector3(0,2.13f,0)));
            var created=lightPoint.gameObject.AddComponent<Light>(); created.type=LightType.Spot;
            created.intensity=3f; created.range=1.3f; created.spotAngle=36f; created.innerSpotAngle=25f; created.shadows=LightShadows.None;
        }
        var faceLight=lightPoint.GetComponent<Light>(); faceLight.enabled=false;
        // 재실행할 때 사용자가 옮긴 PeekPoint와 씬의 다른 경로·모델 설정은 유지합니다.
        var setup=new SerializedObject(helper);
        setup.FindProperty("door").objectReferenceValue=door;
        setup.FindProperty("mother").objectReferenceValue=mother;
        setup.FindProperty("peekPoint").objectReferenceValue=point;
        setup.FindProperty("faceLight").objectReferenceValue=faceLight;
        setup.ApplyModifiedPropertiesWithoutUndo();
        basic.FindProperty("doorGapPeek").objectReferenceValue=helper; basic.ApplyModifiedPropertiesWithoutUndo();
        rapid.FindProperty("doorGapPeek").objectReferenceValue=helper; rapid.ApplyModifiedPropertiesWithoutUndo();
        var profile=new SerializedObject(director).FindProperty("hardDifficultyProfile").objectReferenceValue as MainGameDifficultyProfile;
        if(profile!=null) { EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile); }
        var scene=director.gameObject.scene; EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("어려움 일반·돌진 방문의 문틈 재등장과 PeekPoint 연결 완료");
    }
}

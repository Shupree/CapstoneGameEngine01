using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;



namespace GE.Art.Editor
{
    /// <summary>
    /// 엄마 캐릭터의 부족한 동작(걷기·창문 들이밀기·일어서기)을 Humanoid 근육 값으로 직접 만들어
    /// Mother.controller에 연결하는 Editor 전용 도구.
    ///
    /// - Walk: Mixamo Run 클립의 근육 곡선을 늘이고(주기 1.1초) 진폭을 줄이며 자세를 Idle 쪽으로 섞어 만든다.
    ///   근육의 부호와 팔다리 박자를 Run에서 그대로 이어받으므로 방향이 뒤집힐 걱정이 없다.
    /// - Peek: 창문 들이밀기 자세. 이벤트가 몸을 옆으로 눕혀 머리를 방 안으로 넣으므로, 두 팔은 머리 위(방 안)로 뻗고
    ///   고개를 들어 침대를 본다. 2초 주기로 손을 더듬듯 조금 움직인다.
    /// - GetUp: 몸을 앞으로 숙이고 쪼그려 앉은 자세에서 Idle로 일어서는 1.2초 동작. 재생 위치는 이벤트가 진행도로 직접 지정한다.
    ///
    /// 근육 부호(이 모델에서 렌더링으로 확인): Spine/Chest Front-Back +는 앞으로 숙임, Nod Down-Up +는 고개 듦,
    /// Arm Down-Up +는 팔 올림, Arm Front-Back −는 팔을 앞으로, Upper Leg Front-Back −는 허벅지를 앞으로 듦,
    /// Lower Leg/Forearm Stretch −는 굽힘. Humanoid는 척추를 굽혀도 몸통 기준 회전을 유지하려고 골반을 반대로 기울이므로,
    /// 상체 전체를 숙일 때는 근육 대신 몸 회전(BodyPitch → RootQ)을 쓴다.
    ///
    /// Mother.controller의 Base Layer는 이 도구가 다시 구성한다.
    /// - Locomotion(기본): Speed(실제 이동 속도, m/s) 1D 블렌드 트리. 0 = Idle, WalkThreshold = Walk, RunThreshold 이상 = Run.
    /// - Peek, GetUp: 스크립트가 Play/CrossFade로 직접 들어간다(전이 없음). GetUp은 상태 속도 0이라 진행도로만 움직인다.
    /// 걷기·달리기의 발이 미끄러지지 않도록, 클립의 실제 보폭 속도를 측정해 블렌드 트리의 재생 배율(timeScale)을 맞춘다.
    /// MotherActorController의 기존 규칙(일반 방문 Animator.speed 0.45, 돌진은 이벤트의 재생 속도)은 그대로 두고,
    /// 그 값에서 발 속도가 이동 속도와 같아지도록 Walk 배율을 계산한다. 돌진 재생 속도 권장값은 결과 문자열로 돌려준다.
    /// </summary>
    public static class MotherAnimationBuilder
    {
        private const string AnimationDir = "Assets/_Art/Animations/Mother";
        private const string GeneratedDir = AnimationDir + "/Generated";
        private const string IdleFbx = AnimationDir + "/Mother_Idle.fbx";
        private const string RunFbx = AnimationDir + "/Mother_Run.fbx";
        private const string ControllerPath = AnimationDir + "/Mother.controller";
        private const string ActorPrefab = "Assets/_Art/Prefabs/MotherRealistic.prefab";

        // 상태 이름은 런타임에서 재생하는 MotherActorController와 같은 상수를 쓴다.
        private const string LocomotionState = MotherActorController.LocomotionState;
        private const string PeekState = MotherActorController.PeekState;
        private const string GetUpState = MotherActorController.GetUpState;

        // MainGame 기준값: 일반 이동 속도(m/s)와 그때의 Animator.speed(MotherActorController 기본값), 배우 크기.
        private const float NormalMoveSpeed = 1.2f;
        private const float NormalPlaybackSpeed = 0.45f;
        private const float ActorScale = 1.5f;
        // 블렌드 트리 기준 속도(m/s). MotherActorController가 이동 중 Speed에 실제 이동 속도를 넣는다(제자리 돌기는 0 = Idle).
        private const float WalkThreshold = NormalMoveSpeed;
        private const float RunThreshold = 4f;

        private const float WalkCycleSeconds = 1.1f;
        private const float SampleRate = 30f;

        [MenuItem("Tools/Art/Build Mother Generated Animations")]
        public static string Build()
        {
            AnimationClip idle = LoadFbxClip(IdleFbx);
            AnimationClip run = LoadFbxClip(RunFbx);
            EnsureFolder(GeneratedDir);

            AnimationClip walk = SaveClip(BuildWalk(idle, run), "Mother_Walk", true);
            AnimationClip peek = SaveClip(BuildPeek(idle), "Mother_Peek", true);
            AnimationClip getUp = SaveClip(BuildGetUp(idle), "Mother_GetUp", false);
            // 덮어쓴 클립의 내부 Humanoid 데이터가 갱신되도록 저장·재임포트한 뒤 측정한다.
            AssetDatabase.SaveAssets();
            foreach (AnimationClip clip in new[] { walk, peek, getUp })
                AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(clip), ImportAssetOptions.ForceUpdate);

            // 실제 보폭 속도(m/s, 배우 크기 포함, 재생 배율 1 기준)를 재서 발 미끄러짐을 없앨 배율을 정한다.
            float walkNatural = MeasureGroundSpeed(walk);
            float runNatural = MeasureGroundSpeed(run);
            float walkTimeScale = NormalMoveSpeed / (NormalPlaybackSpeed * Mathf.Max(0.01f, walkNatural));

            RebuildController(idle, walk, run, peek, getUp, walkTimeScale);
            AssetDatabase.SaveAssets();
            return $"walk natural={walkNatural:F2} m/s → timeScale {walkTimeScale:F2} (playback {NormalPlaybackSpeed}, move {NormalMoveSpeed} m/s); " +
                   $"run natural={runNatural:F2} m/s → rush 8.25 m/s needs playback {8.25f / Mathf.Max(0.01f, runNatural):F2}";
        }

        // ---------------- 클립 생성 ----------------

        /// <summary>
        /// Run을 바탕으로 한 걷기. 근육마다 (Idle 자세) + 자세 섞기 b × (Run 평균 − Idle) + 진폭 a × (Run 변화량)으로 만든다.
        /// 다리는 진폭을 줄이고 무릎을 더 펴서 체공 없는 걸음이 되게 하고, 상체 숙임과 팔 흔들기는 작게 남긴다.
        /// </summary>
        private static AnimationClip BuildWalk(AnimationClip idle, AnimationClip run)
        {
            var clip = new AnimationClip { name = "Mother_Walk", frameRate = SampleRate };
            int frames = Mathf.RoundToInt(WalkCycleSeconds * SampleRate);
            foreach (EditorCurveBinding binding in MuscleBindings(run))
            {
                AnimationCurve runCurve = AnimationUtility.GetEditorCurve(run, binding);
                AnimationCurve idleCurve = AnimationUtility.GetEditorCurve(idle, binding);
                if (runCurve == null || idleCurve == null) continue;
                float idleValue = idleCurve.Evaluate(0f);
                float mean = Enumerable.Range(0, frames).Average(i => runCurve.Evaluate(i / (float)frames * run.length));
                (float a, float b) = WalkBlend(binding.propertyName);

                var curve = new AnimationCurve();
                for (int i = 0; i <= frames; i++)
                {
                    float t = i / (float)frames;
                    float runValue = runCurve.Evaluate((t % 1f) * run.length);
                    curve.AddKey(t * WalkCycleSeconds, idleValue + b * (mean - idleValue) + a * (runValue - mean));
                }
                SmoothLoop(curve);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
            BlendRootRotation(clip, idle, run, frames, 0.25f, (t, len) => (t % 1f) * len, WalkCycleSeconds);
            return clip;
        }

        // 부위별 (진폭 a, 자세 섞기 b). 손가락·눈·턱은 Idle 그대로 둔다.
        private static (float a, float b) WalkBlend(string muscle)
        {
            if (muscle.Contains("Hand.") || muscle.Contains("Eye") || muscle.Contains("Jaw")) return (0f, 0f);
            if (muscle == "RootT.y") return (0.35f, 0.25f);
            if (muscle.StartsWith("RootT")) return (0.3f, 0.2f);
            if (muscle.Contains("Lower Leg Stretch")) return (0.8f, 0.1f);
            if (muscle.Contains("Leg") || muscle.Contains("Foot") || muscle.Contains("Toes")) return (0.65f, 0.15f);
            if (muscle.Contains("Arm") || muscle.Contains("Shoulder") || muscle.Contains("Hand")) return (0.45f, 0.1f);
            return (0.3f, 0.15f); // 척추·가슴·목·머리
        }

        /// <summary>
        /// 창문 들이밀기 자세. 창문 지점은 몸을 옆으로 눕혀 머리 쪽(몸의 위)이 방 안을 향하므로,
        /// 두 팔을 머리 위로 뻗어 방 안으로 손을 내밀고 목·고개를 들어 침대 쪽을 본다.
        /// 1초 지점에서 팔꿈치·손목·고개가 조금 움직여(2초 반복) 정지 화면처럼 보이지 않게 한다.
        /// </summary>
        private static AnimationClip BuildPeek(AnimationClip idle)
        {
            Dictionary<string, float> pose = IdlePose(idle);
            foreach (string side in new[] { "Left", "Right" })
            {
                pose[$"{side} Shoulder Down-Up"] = 0.3f;
                pose[$"{side} Arm Down-Up"] = 0.85f;
                pose[$"{side} Arm Front-Back"] = -0.25f;
                pose[$"{side} Forearm Stretch"] = 0.7f;
                pose[$"{side} Hand Down-Up"] = -0.35f;
                pose[$"{side} Lower Leg Stretch"] = 0.6f;
            }
            pose["Spine Front-Back"] = 0.15f;
            pose["Neck Nod Down-Up"] = 0.45f;
            pose["Head Nod Down-Up"] = 0.55f;

            var keys = new List<(float time, Dictionary<string, float> pose)>
            {
                (0f, pose),
                (1f, Offset(pose, ("Left Forearm Stretch", -0.15f), ("Right Forearm Stretch", 0.08f), ("Left Arm Down-Up", -0.08f),
                    ("Left Hand Down-Up", 0.2f), ("Head Tilt Left-Right", 0.1f), ("Head Nod Down-Up", -0.06f))),
                (2f, pose),
            };
            return BuildPoseClip("Mother_Peek", idle, keys, ground: false);
        }

        /// <summary>
        /// 몸을 앞으로 숙이고(BodyPitch) 무릎을 깊게 굽혀 쪼그린 자세에서 Idle로 일어서는 동작.
        /// 각 키의 발 높이·앞뒤 위치는 Idle과 같아지도록 몸 중심(RootT)을 자동으로 맞춰 발이 바닥에 붙어 있게 한다.
        /// </summary>
        private static AnimationClip BuildGetUp(AnimationClip idle)
        {
            Dictionary<string, float> stand = IdlePose(idle);
            stand[BodyPitch] = 0f;
            var crouch = new Dictionary<string, float>(stand);
            foreach (string side in new[] { "Left", "Right" })
            {
                crouch[$"{side} Upper Leg Front-Back"] = -0.9f;
                crouch[$"{side} Lower Leg Stretch"] = -0.9f;
                crouch[$"{side} Foot Up-Down"] = -0.3f;
                crouch[$"{side} Arm Front-Back"] = -0.3f;
                crouch[$"{side} Arm Down-Up"] = -0.55f;
                crouch[$"{side} Forearm Stretch"] = 0.7f;
            }
            crouch["Spine Front-Back"] = 0.4f;
            crouch["Chest Front-Back"] = 0.2f;
            crouch["Head Nod Down-Up"] = 0.5f;
            crouch[BodyPitch] = 35f;

            Dictionary<string, float> half = Lerp(crouch, stand, 0.5f);
            var keys = new List<(float time, Dictionary<string, float> pose)> { (0f, crouch), (0.55f, half), (1.2f, stand) };
            return BuildPoseClip("Mother_GetUp", idle, keys, ground: true);
        }

        // 자세 사전에서 근육이 아닌 값: 몸 전체를 앞으로 숙이는 각도(도). RootQ에 Idle 회전 × X축 회전으로 들어간다.
        private const string BodyPitch = "BodyPitch";

        /// <summary>
        /// 근육 이름 → 값 사전을 키프레임으로 바꿔 클립을 만든다.
        /// ground가 켜져 있으면 각 키를 배우 모델에 적용해 보고, 낮은 발의 높이와 두 발의 앞뒤 중심이 Idle과 같아지도록
        /// RootT.y·RootT.z를 고친다. RootT는 humanScale로 나눈 단위라 위치 차이를 humanScale로 나눠 더한다.
        /// </summary>
        private static AnimationClip BuildPoseClip(string name, AnimationClip idle, List<(float time, Dictionary<string, float> pose)> keys, bool ground)
        {
            if (ground)
            {
                using var sampler = PoseSampler.Create();
                if (sampler != null)
                {
                    (float targetY, float targetZ) = sampler.FootContact(idle, 0f);
                    for (int k = 0; k < keys.Count; k++)
                    {
                        var pose = new Dictionary<string, float>(keys[k].pose);
                        for (int iteration = 0; iteration < 2; iteration++)
                        {
                            AnimationClip probe = WritePoseClip("probe", idle, new List<(float, Dictionary<string, float>)> { (0f, pose), (1f, pose) });
                            (float y, float z) = sampler.FootContact(probe, 0f);
                            Object.DestroyImmediate(probe);
                            pose["RootT.y"] += (targetY - y) / sampler.HumanScale;
                            pose["RootT.z"] += (targetZ - z) / sampler.HumanScale;
                        }
                        keys[k] = (keys[k].time, pose);
                    }
                }
            }
            return WritePoseClip(name, idle, keys);
        }

        private static AnimationClip WritePoseClip(string name, AnimationClip idle, List<(float time, Dictionary<string, float> pose)> keys)
        {
            var clip = new AnimationClip { name = name, frameRate = SampleRate };
            foreach (EditorCurveBinding binding in MuscleBindings(idle))
            {
                var curve = new AnimationCurve();
                foreach (var key in keys) curve.AddKey(new Keyframe(key.time, key.pose[binding.propertyName]));
                for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
            // 몸 회전: Idle 회전에 BodyPitch(없으면 0)만큼 앞으로 숙인 회전. 성분 순서는 w, x, y, z.
            EditorCurveBinding[] rootQ = RootRotationBindings(idle).OrderBy(b => b.propertyName).ToArray();
            if (rootQ.Length == 4)
            {
                float[] idleQ = rootQ.Select(b => AnimationUtility.GetEditorCurve(idle, b).Evaluate(0f)).ToArray();
                var baseRotation = new Quaternion(idleQ[1], idleQ[2], idleQ[3], idleQ[0]);
                var curves = rootQ.Select(_ => new AnimationCurve()).ToArray();
                foreach (var key in keys)
                {
                    float pitch = key.pose.TryGetValue(BodyPitch, out float value) ? value : 0f;
                    Quaternion q = baseRotation * Quaternion.Euler(pitch, 0f, 0f);
                    curves[0].AddKey(key.time, q.w); curves[1].AddKey(key.time, q.x); curves[2].AddKey(key.time, q.y); curves[3].AddKey(key.time, q.z);
                }
                for (int i = 0; i < 4; i++)
                {
                    for (int j = 0; j < curves[i].length; j++) curves[i].SmoothTangents(j, 0f);
                    AnimationUtility.SetEditorCurve(clip, rootQ[i], curves[i]);
                }
            }
            return clip;
        }

        // ---------------- 곡선 도우미 ----------------

        // Humanoid 근육과 몸 위치(RootT)만 쓴다. 손발 IK 목표(…FootT/Q, …HandT/Q)와 몸 회전(RootQ)은 따로 다룬다.
        private static IEnumerable<EditorCurveBinding> MuscleBindings(AnimationClip clip) =>
            AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Animator) && !b.propertyName.StartsWith("RootQ")
                && !System.Text.RegularExpressions.Regex.IsMatch(b.propertyName, @"^(Left|Right)(Foot|Hand)[TQ]\."));

        private static IEnumerable<EditorCurveBinding> RootRotationBindings(AnimationClip clip) =>
            AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Animator) && b.propertyName.StartsWith("RootQ"));

        private static Dictionary<string, float> IdlePose(AnimationClip idle) =>
            MuscleBindings(idle).ToDictionary(b => b.propertyName, b => AnimationUtility.GetEditorCurve(idle, b).Evaluate(0f));

        private static Dictionary<string, float> Offset(Dictionary<string, float> pose, params (string name, float delta)[] deltas)
        {
            var result = new Dictionary<string, float>(pose);
            foreach (var (name, delta) in deltas) result[name] += delta;
            return result;
        }

        private static Dictionary<string, float> Lerp(Dictionary<string, float> a, Dictionary<string, float> b, float t) =>
            a.ToDictionary(p => p.Key, p => Mathf.Lerp(p.Value, b[p.Key], t));

        // Idle과 Run의 몸 회전(쿼터니언)을 weight만큼 섞는다. 네 성분을 따로 섞지 않고 Slerp 후 정규화한다.
        private static void BlendRootRotation(AnimationClip clip, AnimationClip idle, AnimationClip run, int frames, float weight,
            System.Func<float, float, float> runTime, float cycleSeconds)
        {
            var bindings = RootRotationBindings(run).OrderBy(b => b.propertyName).ToArray(); // w, x, y, z
            if (bindings.Length != 4) return;
            AnimationCurve[] idleCurves = bindings.Select(b => AnimationUtility.GetEditorCurve(idle, b)).ToArray();
            AnimationCurve[] runCurves = bindings.Select(b => AnimationUtility.GetEditorCurve(run, b)).ToArray();
            var outCurves = bindings.Select(_ => new AnimationCurve()).ToArray();
            var idleQ = new Quaternion(idleCurves[1].Evaluate(0), idleCurves[2].Evaluate(0), idleCurves[3].Evaluate(0), idleCurves[0].Evaluate(0));
            for (int i = 0; i <= frames; i++)
            {
                float t = i / (float)frames;
                float rt = runTime(t, run.length);
                var runQ = new Quaternion(runCurves[1].Evaluate(rt), runCurves[2].Evaluate(rt), runCurves[3].Evaluate(rt), runCurves[0].Evaluate(rt));
                Quaternion q = Quaternion.Slerp(idleQ, runQ, weight);
                float time = t * cycleSeconds;
                outCurves[0].AddKey(time, q.w); outCurves[1].AddKey(time, q.x); outCurves[2].AddKey(time, q.y); outCurves[3].AddKey(time, q.z);
            }
            for (int i = 0; i < 4; i++)
            {
                SmoothLoop(outCurves[i]);
                AnimationUtility.SetEditorCurve(clip, bindings[i], outCurves[i]);
            }
        }

        // 반복 클립의 처음과 끝 값을 맞추고 접선을 부드럽게 한다.
        private static void SmoothLoop(AnimationCurve curve)
        {
            if (curve.length > 1)
            {
                Keyframe last = curve[curve.length - 1];
                last.value = curve[0].value;
                curve.MoveKey(curve.length - 1, last);
            }
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
        }

        // ---------------- 보폭 속도 측정 ----------------

        /// <summary>
        /// 클립을 배우 모델에 재생 배율 1로 적용해, 발이 땅에 닿아 있는 동안 발이 몸 뒤로 미끄러지는 속도를 잰다.
        /// 이 값이 발이 미끄러지지 않는 이동 속도(m/s)다. 배우 크기(1.5배)를 곱해 MainGame 기준으로 돌려준다.
        /// </summary>
        private static float MeasureGroundSpeed(AnimationClip clip)
        {
            using var sampler = PoseSampler.Create();
            if (sampler == null) return 0f;
            int samples = 60;
            var leftZ = new float[samples]; var leftY = new float[samples];
            var rightZ = new float[samples]; var rightY = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                (Vector3 left, Vector3 right) = sampler.Feet(clip, clip.length * i / samples);
                leftZ[i] = left.z; leftY[i] = left.y;
                rightZ[i] = right.z; rightY[i] = right.y;
            }
            float dt = clip.length / samples;
            float speed = SupportFootSpeed(leftZ, leftY, rightZ, rightY, dt);
            return speed * ActorScale;
        }

        /// <summary>
        /// 배우 프리팹을 원점·크기 1로 임시 생성해 클립의 한 시점을 적용하고 발 위치를 읽는다.
        /// 편집 모드에서는 PlayableGraph가 뼈에 적용되지 않으므로 AnimationMode 샘플링을 쓴다. 씬에는 저장되지 않는다.
        /// </summary>
        private sealed class PoseSampler : System.IDisposable
        {
            private GameObject instance;
            private Animator animator;
            private Transform leftFoot;
            private Transform rightFoot;

            public float HumanScale => animator.humanScale;

            public static PoseSampler Create()
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ActorPrefab);
                if (prefab == null) return null;
                var sampler = new PoseSampler { instance = Object.Instantiate(prefab) };
                sampler.instance.hideFlags = HideFlags.HideAndDontSave;
                sampler.instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                sampler.instance.transform.localScale = Vector3.one;
                sampler.animator = sampler.instance.GetComponentInChildren<Animator>();
                sampler.animator.applyRootMotion = false;
                sampler.leftFoot = sampler.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                sampler.rightFoot = sampler.animator.GetBoneTransform(HumanBodyBones.RightFoot);
                AnimationMode.StartAnimationMode();
                return sampler;
            }

            public (Vector3 left, Vector3 right) Feet(AnimationClip clip, float time)
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, clip, time);
                AnimationMode.EndSampling();
                return (leftFoot.position, rightFoot.position);
            }

            // 낮은 발의 높이와 두 발의 앞뒤 중심.
            public (float y, float z) FootContact(AnimationClip clip, float time)
            {
                (Vector3 left, Vector3 right) = Feet(clip, time);
                return (Mathf.Min(left.y, right.y), (left.z + right.z) * 0.5f);
            }

            public void Dispose()
            {
                AnimationMode.StopAnimationMode();
                if (instance != null) Object.DestroyImmediate(instance);
            }
        }

        // 매 시점 더 낮은 발(체중을 받치는 발)이 몸 뒤로 움직이는 속도의 평균. 걷기는 발을 조금만 들어 높이 기준만으로는
        // 앞으로 옮기는 발까지 섞이므로, 두 발 중 낮은 쪽을 고른다.
        private static float SupportFootSpeed(float[] leftZ, float[] leftY, float[] rightZ, float[] rightY, float dt)
        {
            float sum = 0f;
            for (int i = 0; i < leftZ.Length; i++)
            {
                int next = (i + 1) % leftZ.Length;
                bool leftSupports = leftY[i] + leftY[next] <= rightY[i] + rightY[next];
                sum += leftSupports ? leftZ[i] - leftZ[next] : rightZ[i] - rightZ[next];
            }
            return Mathf.Max(0f, sum / (leftZ.Length * dt));
        }

        // ---------------- 컨트롤러 ----------------

        /// <summary>
        /// Base Layer를 Locomotion(블렌드 트리)·Peek·GetUp 세 상태로 다시 만든다. 파라미터는 기존 Speed 하나를 그대로 쓴다.
        /// 걷기의 timeScale은 일반 방문(Animator.speed 0.45, 1.2 m/s)에서 발 속도가 이동 속도와 같아지도록 계산한 값이다.
        /// </summary>
        private static void RebuildController(AnimationClip idle, AnimationClip walk, AnimationClip run, AnimationClip peek, AnimationClip getUp, float walkTimeScale)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) throw new FileNotFoundException($"컨트롤러가 없습니다. 먼저 Tools > Art > Setup Mother Animations를 실행하세요: {ControllerPath}");
            if (!controller.parameters.Any(p => p.name == "Speed")) controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState state in machine.states.ToArray()) machine.RemoveState(state.state);
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions.ToArray()) machine.RemoveAnyStateTransition(transition);

            AnimatorState locomotion = controller.CreateBlendTreeInController(LocomotionState, out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.blendType = BlendTreeType.Simple1D;
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, WalkThreshold);
            tree.AddChild(run, RunThreshold);
            ChildMotion[] children = tree.children;
            children[1].timeScale = walkTimeScale;
            tree.children = children;
            machine.defaultState = locomotion;

            AnimatorState peekState = machine.AddState(PeekState);
            peekState.motion = peek;
            AnimatorState getUpState = machine.AddState(GetUpState);
            getUpState.motion = getUp;
            getUpState.speed = 0f; // 이벤트가 진행도로 normalizedTime을 직접 지정한다.

            EditorUtility.SetDirty(controller);
        }

        // ---------------- 에셋 ----------------

        private static AnimationClip SaveClip(AnimationClip clip, string name, bool loop)
        {
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = $"{GeneratedDir}/{name}.anim";
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }
            // 같은 에셋을 덮어써 GUID(컨트롤러 참조)를 유지한다.
            EditorUtility.CopySerialized(clip, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(clip);
            return existing;
        }

        private static AnimationClip LoadFbxClip(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"))
            ?? throw new FileNotFoundException($"애니메이션 클립을 찾을 수 없습니다: {path}");

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}

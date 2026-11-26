// 生成开发场景和渲染资源，并提供 Windows 开发版的构建入口。
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Suixingtan.Editor
{
    public static class SuixingtanSetup
    {
        [MenuItem("东方碎星谭/构建 Windows 开发版")]
        public static void Build()
        {
            Setup();
            Directory.CreateDirectory("游戏构建/Windows开发版");
            var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes, "游戏构建/Windows开发版/东方碎星谭.exe", BuildTarget.StandaloneWindows64, BuildOptions.Development);
            Debug.Log("SXT_BUILD_" + report.summary.result);
        }

        [MenuItem("东方碎星谭/生成开发场景与渲染配置")]
        public static void Setup()
        {
            const string resources = "Assets/Resources/";
            Directory.CreateDirectory(resources);
            var renderer = AssetDatabase.LoadAssetAtPath<Renderer2DData>(resources + "二维渲染器.asset");
            if (!renderer)
            {
                renderer = ScriptableObject.CreateInstance<Renderer2DData>();
                AssetDatabase.CreateAsset(renderer, resources + "二维渲染器.asset");
            }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(resources + "通用渲染管线.asset");
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, resources + "通用渲染管线.asset");
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            string controllerPath = resources + "灵梦动画控制器.controller";
            if (!File.Exists(controllerPath))
            {
                var c = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                c.AddParameter("State", AnimatorControllerParameterType.Int);
                c.AddParameter("MoveX", AnimatorControllerParameterType.Float);
                c.AddParameter("MoveY", AnimatorControllerParameterType.Float);
                var sm = c.layers[0].stateMachine;
                string[] names = {"待机", "移动", "冲刺", "防御", "普通攻击", "符卡", "受击", "死亡"};
                for (int i = 0; i < names.Length; i++)
                {
                    var clip = new AnimationClip{name = names[i], frameRate = 12};
                    float scale = i == 2 ? .8f : i == 3 ? 1.12f : i == 5 ? 1.3f : i == 7 ? .3f : 1;
                    clip.SetCurve("", typeof(Transform), "localScale.x", AnimationCurve.Constant(0, .2f, scale));
                    AssetDatabase.CreateAsset(clip, resources + "灵梦-" + names[i] + ".anim");
                    var state = sm.AddState(names[i]);
                    state.motion = clip;
                    if (i == 0)
                        sm.defaultState = state;
                    var tr = sm.AddAnyStateTransition(state);
                    tr.hasExitTime = false;
                    tr.duration = .04f;
                    tr.canTransitionToSelf = false;
                    tr.AddCondition(AnimatorConditionMode.Equals, i, "State");
                }
            }

            const string scenePath = "Assets/场景/游戏启动.unity";
            if (!File.Exists(scenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, scenePath);
                EditorSceneManager.CloseScene(scene, true);
            }

            EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(scenePath, true)};
            PlayerSettings.productName = "东方碎星谭";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            AssetDatabase.SaveAssets();
            Debug.Log("SUIXINGTAN_SETUP_OK");
        }
    }
}

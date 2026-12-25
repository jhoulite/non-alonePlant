using System.Linq; using UnityEditor; using UnityEngine;
// 輸出前的設定：切片場景排第一、範例場景不打包、不送硬體統計
EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/_Slice/Scenes/Slice.unity", true), new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", false) };
var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").First()); so.FindProperty("submitAnalytics").boolValue = false; so.ApplyModifiedProperties();
PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "local.nonaloneplant.slice");      // 只給作者自己玩的識別名，也決定試玩紀錄的資料夾；正式名稱未定
var ed = EditorUserBuildSettings.development; EditorUserBuildSettings.development = false; EditorUserBuildSettings.connectProfiler = false; EditorUserBuildSettings.allowDebugging = false; AssetDatabase.SaveAssets();
return $"id={PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone)}; was dev={ed}; submitAnalytics={so.FindProperty("submitAnalytics").boolValue}; scenes={string.Join(",", EditorBuildSettings.scenes.Select(s => s.path + ":" + s.enabled))}";

// Minimal signatures of UnityEditor used by God's Rhythm, for compile checks only.
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UnityEditor
{
    public delegate void CallbackFunction();
    [AttributeUsage(AttributeTargets.Class)] public sealed class InitializeOnLoadAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MenuItemAttribute : Attribute { public MenuItemAttribute(string itemName) { } public MenuItemAttribute(string itemName, bool isValidateFunction) { } public int priority; }
    public static class EditorApplication { public static CallbackFunction delayCall; public static bool isPlaying { get; set; } public static bool isPlayingOrWillChangePlaymode => false; }
    public static class SessionState { public static bool GetBool(string key, bool defaultValue) => defaultValue; public static void SetBool(string key, bool value) { } }
    public static class EditorPrefs { public static bool GetBool(string key, bool defaultValue = false) => defaultValue; public static void SetBool(string key, bool value) { } }
    public class SceneAsset : UnityEngine.Object { }
    public static class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string path) where T : UnityEngine.Object => null;
        public static void CreateAsset(UnityEngine.Object asset, string path) { }
        public static bool DeleteAsset(string path) => true;
        public static bool IsValidFolder(string path) => true;
        public static string CreateFolder(string parentFolder, string newFolderName) => "";
        public static void SaveAssets() { }
        public static void AddObjectToAsset(UnityEngine.Object objectToAdd, UnityEngine.Object assetObject) { }
    }
    public static class EditorUtility
    {
        public static bool DisplayDialog(string title, string message, string ok, string cancel = "") => true;
        public static void SetDirty(UnityEngine.Object target) { }
    }
    public static class Selection { public static GameObject activeGameObject { get; set; } }
    public class EditorBuildSettingsScene { public EditorBuildSettingsScene(string path, bool enabled) { } public string path; public bool enabled; }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes { get; set; } }
    public static class ShaderUtil { public static bool ShaderHasError(Shader shader) => false; }
}
namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup { EmptyScene, DefaultGameObjects }
    public enum NewSceneMode { Single, Additive }
    public enum OpenSceneMode { Single, Additive, AdditiveWithoutLoading }
    public static class EditorSceneManager
    {
        public static bool SaveCurrentModifiedScenesIfUserWantsTo() => true;
        public static Scene NewScene(NewSceneSetup setup, NewSceneMode mode = NewSceneMode.Single) => default;
        public static bool SaveScene(Scene scene, string dstScenePath = "", bool saveAsCopy = false) => true;
        public static Scene OpenScene(string scenePath, OpenSceneMode mode = OpenSceneMode.Single) => default;
    }
}

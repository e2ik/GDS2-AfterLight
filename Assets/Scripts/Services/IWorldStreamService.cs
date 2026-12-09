using System.Collections;
using UnityEngine.SceneManagement;

public interface IWorldStreamService
{
    bool IsAligning { get; }
    bool UsesResidentScenes { get; }
    bool ActivateResident(string sceneName);
    void MakeResident(Scene scene);
    void StreamAndStitchScene(string sceneToLoad, string sourceAnchorID, string targetAnchorID);
    void UnloadStreamedScene(string sceneName);
    IEnumerator PreloadScenes();
    event System.Action<Scene> OnSceneStreamed;
}
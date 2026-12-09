using System.Collections;
using FMOD.Studio;
using FMODUnity;

public interface IMusicService
{
    bool IsAvailable { get; }
    bool IsBossMusicActive { get; }
    float StopFadeDuration { get; }
    bool FadeWhilePaused { get; set; }

    void PlayMusic(EventReference musicEvent, bool fadeOutPrevious = true);
    void SwitchMusic(EventReference newLevelEvent, bool isBossMusic = false, bool fadeOutPrevious = true);
    void PlayMenuMusic();
    bool SetAreaMusicForScene(string sceneName, bool interruptBoss = true);
    void StopMusic(bool fadeout = true);
    IEnumerator FadeOutAndRelease(EventInstance inst, float duration);
    void SetPaused(bool paused);
    void StopMusicForCutscene();
    void RestartMusic();
    void SetTargetIntensity(float normalized, bool instant = false);
    void AddIntensity(float amount);
    void SetBossIntensity(float healthPercent, float fullIntensityAtHealth = 0f);
    void ExitBossMusicToPrevious(bool fadeOutPrevious = true);
    void SetLocalParameterLabel(string parameterName, string label);
    void ClearLocalParameters();
}

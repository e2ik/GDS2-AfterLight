using System.Collections;
using FMOD.Studio;
using FMODUnity;

public sealed class NullMusicService : IMusicService
{
    public static readonly NullMusicService Instance = new NullMusicService();

    private NullMusicService() { }

    public bool IsAvailable => false;
    public bool IsBossMusicActive => false;
    public float StopFadeDuration => 0f;
    public bool FadeWhilePaused { get; set; }

    public void PlayMusic(EventReference musicEvent, bool fadeOutPrevious = true) { }
    public void SwitchMusic(EventReference newLevelEvent, bool isBossMusic = false, bool fadeOutPrevious = true) { }
    public void PlayMenuMusic() { }
    public bool SetAreaMusicForScene(string sceneName, bool interruptBoss = true) => false;
    public void StopMusic(bool fadeout = true) { }

    public IEnumerator FadeOutAndRelease(EventInstance inst, float duration)
    {
        if (inst.isValid())
        {
            inst.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            inst.release();
        }

        yield break;
    }

    public void SetPaused(bool paused) { }
    public void StopMusicForCutscene() { }
    public void RestartMusic() { }
    public void SetTargetIntensity(float normalized, bool instant = false) { }
    public void AddIntensity(float amount) { }
    public void SetBossIntensity(float healthPercent, float fullIntensityAtHealth = 0f) { }
    public void ExitBossMusicToPrevious(bool fadeOutPrevious = true) { }
    public void SetLocalParameterLabel(string parameterName, string label) { }
    public void ClearLocalParameters() { }
}

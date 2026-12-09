using System;
using System.Collections;
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using STOP_MODE = FMOD.Studio.STOP_MODE;


public class MusicManager : MonoBehaviour, IMusicService
{
    [Serializable]
    public class AreaMusicEntry
    {
        public string areaName;
        public string[] sceneNames;
        public EventReference musicEvent;
    }

    [SerializeField] private EventReference defaultMusicEvent;
    [SerializeField] private List<AreaMusicEntry> areaMusic = new List<AreaMusicEntry>();
    [SerializeField] private float smoothSpeed = 2f;
    [SerializeField] private float decayPerSecond = 0.125f;
    [SerializeField] private float decayDelay = 1.5f;
    [SerializeField] private float crossfadeDuration = 1.5f;
    [SerializeField] private float stopFadeDuration = 0.7f;
    [SerializeField, Range(0f, 1f)] private float idleFloor = 0f;
    public float StopFadeDuration => stopFadeDuration;
    public bool FadeWhilePaused { get; set; }
    
    private EventInstance _instance;
    public bool IsBossMusicActive => _bossMode;

    private Coroutine _crossfadeRoutine;
    private EventInstance _fadingOutInstance;
    
    private PARAMETER_ID _intensityParamId;
    private PARAMETER_ID _pauseParamId;
    private bool _hasPauseParam;
    private PARAMETER_ID _loopParamId;
    private bool _hasLoopParam;

    private float _intensityMin;
    private float _intensityMax;

    private float _currentNormalized;
    private float _targetNormalized;
    private float _decayDelayTimer;
    private bool _bossMode;
    private bool _hasUnlockedAudio = false;
    private EventReference _pendingEvent;
    private bool _hasGlobalParams;
    private bool _loggedMissingParams;
    private const float ParamRetryInterval = 0.5f;
    private float _paramRetryTimer;

    private EventReference _currentEvent;
    private bool _hasCurrentEvent;
    private EventReference _preBossEvent;
    private bool _hasPreBossEvent;
    private bool _holdMusic;
    private readonly Dictionary<string, string> _localParameterLabels = new Dictionary<string, string>();

    private void Awake()
    {
        if (Services.TryGet(out IMusicService existing) && existing is MusicManager other && other != null && other != this)
        {
            Destroy(gameObject);
            return;
        }

        Services.Register<IMusicService>(this);
        DontDestroyOnLoad(gameObject);

        CacheGlobalParameters();

#if UNITY_WEBGL && !UNITY_EDITOR
        if (!AudioUnlocked)
        {
            _pendingEvent = defaultMusicEvent;
            return;
        }
#endif
        _hasUnlockedAudio = true;
        PlayMusic(defaultMusicEvent);
        _currentEvent = defaultMusicEvent;
        _hasCurrentEvent = true;
    }

    public bool IsAvailable => true;

    private void OnDestroy()
    {
        if (Services.TryGet(out IMusicService current) && ReferenceEquals(current, this))
            Services.Register<IMusicService>(NullMusicService.Instance);
    }

    public static bool AudioUnlocked { get; private set; }

    public static void UnlockAudio()
    {
        AudioUnlocked = true;
        if (Services.TryGet(out IMusicService music) && music is MusicManager manager) manager.PlayPendingMusic();
    }

    private void PlayPendingMusic()
    {
        if (_hasUnlockedAudio || _holdMusic) return;
        _hasUnlockedAudio = true;
        PlayMusic(_pendingEvent);
    }
    
    private void CacheGlobalParameters()
    {
        FMOD.RESULT intensityResult = RuntimeManager.StudioSystem.getParameterDescriptionByName("Intensity", out var intensityDesc);

        if (intensityResult != FMOD.RESULT.OK)
        {
            if (!_loggedMissingParams && RuntimeManager.HaveAllBanksLoaded)
            {
                _loggedMissingParams = true;
                Debug.LogError($"MusicManager: no global 'Intensity' parameter found ({intensityResult})");
            }
            return;
        }
        
        _intensityParamId = intensityDesc.id;
        _intensityMin = intensityDesc.minimum;
        _intensityMax = intensityDesc.maximum;

        _hasPauseParam = RuntimeManager.StudioSystem.getParameterDescriptionByName("Pause", out var pauseDesc) ==
                         FMOD.RESULT.OK;
        if (_hasPauseParam)
            _pauseParamId = pauseDesc.id;

        _hasGlobalParams = true;
    }

    public void PlayMusic(EventReference musicEvent, bool fadeOutPrevious = true)
    {
        if (musicEvent.IsNull) return;
        if (_holdMusic) return;

        EventInstance previousInstance = _instance;
        bool hasPrevious = previousInstance.isValid();

        EventInstance newInstance = RuntimeManager.CreateInstance(musicEvent);
        ApplyStoredLocalParameters(newInstance);

        if (fadeOutPrevious && hasPrevious)
        {
            newInstance.setVolume(0f);
            newInstance.start();

            if (_crossfadeRoutine != null)
            {
                StopCoroutine(_crossfadeRoutine);
                _crossfadeRoutine = null;
                ReleaseFadingOut();
            }

            _crossfadeRoutine = StartCoroutine(CrossfadeRoutine(previousInstance, newInstance));
        }
        else
        {
            if (hasPrevious)
            {
                previousInstance.stop(STOP_MODE.IMMEDIATE);
                previousInstance.release();
            }

            newInstance.setVolume(1f);
            newInstance.start();
        }

        _instance = newInstance;
        
        newInstance.getDescription(out var eventDesc);
        _hasLoopParam = eventDesc.getParameterDescriptionByName("Loop", out var loopDesc) == FMOD.RESULT.OK;

        if (_hasLoopParam)
            _loopParamId = loopDesc.id;
    }

    private void ReleaseFadingOut()
    {
        if (!_fadingOutInstance.isValid()) return;

        _fadingOutInstance.stop(STOP_MODE.IMMEDIATE);
        _fadingOutInstance.release();
        _fadingOutInstance.clearHandle();
    }

    private IEnumerator CrossfadeRoutine(EventInstance fadingOut, EventInstance fadingIn)
    {
        _fadingOutInstance = fadingOut;
        fadingOut.getVolume(out float outStart);
        fadingIn.getVolume(out float inStart);
        float tOut = 0f;
        float tIn = 0f;
        bool outReleased = false;

        while (tIn < crossfadeDuration)
        {
            float cappedReal = Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            tOut += Time.timeScale > 0f ? Time.deltaTime : cappedReal;

            if (Time.timeScale > 0f) tIn += Time.deltaTime;
            else if (FadeWhilePaused) tIn += cappedReal;

            if (!outReleased)
            {
                float outRatio = Mathf.Clamp01(tOut / crossfadeDuration);
                if (fadingOut.isValid())
                    fadingOut.setVolume(outStart * (1f - outRatio));

                if (outRatio >= 1f)
                {
                    ReleaseFadingOut();
                    outReleased = true;
                }
            }

            if (fadingIn.isValid())
                fadingIn.setVolume(Mathf.Lerp(inStart, 1f, Mathf.Clamp01(tIn / crossfadeDuration)));

            yield return null;
        }

        ReleaseFadingOut();

        if (fadingIn.isValid())
            fadingIn.setVolume(1f);

        _crossfadeRoutine = null;
    }

    public void SwitchMusic(EventReference newLevelEvent, bool isBossMusic = false, bool fadeOutPrevious = true)
    {
        bool sameEvent = _hasCurrentEvent && _instance.isValid() && _currentEvent.Guid.Equals(newLevelEvent.Guid);
        bool leavingBossMode = _bossMode && !isBossMusic;
        
        
        if (isBossMusic && !_bossMode)
        {
            _preBossEvent = _currentEvent;
            _hasPreBossEvent = _hasCurrentEvent;
        }
        
        _bossMode = isBossMusic;
        
        if(leavingBossMode)
            _localParameterLabels.Clear();

        if (_holdMusic)
        {
            // Debug.Log("$[MusicManager] SwitchMusic held during cutscene (requested boss music: {isBossMusic})", this);
            if (!newLevelEvent.IsNull)
            {
                _currentEvent = newLevelEvent;
                _hasCurrentEvent = true;
            }

            _currentNormalized = _targetNormalized = isBossMusic ? 0f : idleFloor;
            return;
        }

        if (sameEvent)
            return;
        
        PlayMusic(newLevelEvent, fadeOutPrevious);
        _currentEvent = newLevelEvent;
        _hasCurrentEvent = true;
        _currentNormalized = _targetNormalized = isBossMusic ? 0f : idleFloor;
    }

    public void PlayMenuMusic() => SwitchMusic(defaultMusicEvent, isBossMusic: false);

    public bool SetAreaMusicForScene(string sceneName, bool interruptBoss = true)
    {
        if (_bossMode && !interruptBoss) return false;
        
        foreach (AreaMusicEntry area in areaMusic)
        {
            if (area.musicEvent.IsNull || area.sceneNames == null) continue;
            if (Array.IndexOf(area.sceneNames, sceneName) < 0) continue;
            
            SwitchMusic(area.musicEvent, isBossMusic: false);
            return true;
        }

        return false;
    }

    public void StopMusic(bool fadeout = true)
    {
        if (!_instance.isValid()) return;

        if (fadeout && stopFadeDuration > 0f)
        {
            StartCoroutine(FadeOutAndRelease(_instance, stopFadeDuration));
            _instance = default;
            return;
        }

        _instance.stop(STOP_MODE.IMMEDIATE);
        _instance.release();
    }
    
    public IEnumerator FadeOutAndRelease(EventInstance inst, float duration)
    {
        if (!inst.isValid()) yield break;

        inst.getVolume(out float startVolume);
        float t = 0f;
        while (t < duration)
        {
            if (!inst.isValid()) yield break;
            t += Time.unscaledDeltaTime;
            inst.setVolume(startVolume * (1f - Mathf.Clamp01(t / duration)));
            yield return null;
        }

        if (inst.isValid())
        {
            inst.stop(STOP_MODE.IMMEDIATE);
            inst.release();
        }
    }

    public void SetPaused(bool paused)
    {
        if (!_hasPauseParam)
            return;

        RuntimeManager.StudioSystem.setParameterByID(_pauseParamId, paused ? 1f : 0f);
    }

    public void StopMusicForCutscene()
    {
        _holdMusic = true;

        if (_crossfadeRoutine != null)
        {
            StopCoroutine(_crossfadeRoutine);
            _crossfadeRoutine = null;
            ReleaseFadingOut();
        }
        
        StopMusic(fadeout: true);
    }

    public void RestartMusic()
    {
        _holdMusic = false;

        EventReference toPlay = _hasCurrentEvent ? _currentEvent : defaultMusicEvent;
        PlayMusic(toPlay, fadeOutPrevious: false);
        _currentEvent = toPlay;
        _hasCurrentEvent = true;
        
#if UNITY_WEBGL
        _hasUnlockedAudio = true;
#endif
    }

    public void SetTargetIntensity(float normalized, bool instant = false)
    {
        if (_bossMode)
            return;

        _targetNormalized = Mathf.Clamp01(normalized);
        _decayDelayTimer = decayDelay;

        if (instant)
            _currentNormalized = _targetNormalized;
    }
    public void AddIntensity(float amount)
    {
        if (_bossMode)
            return;

        InternalAddIntensity(amount);
    }

    private void InternalAddIntensity(float amount)
    {
        _targetNormalized = Mathf.Clamp01(_targetNormalized + amount);
        _decayDelayTimer = decayDelay;
    }

    public void SetBossIntensity(float healthPercent, float fullIntensityAtHealth = 0f)
    {
        if (!_bossMode)
            return;

        float lost = 1f - Mathf.Clamp01(healthPercent);
        float range = Mathf.Max(0.01f, 1f - Mathf.Clamp01(fullIntensityAtHealth));
        _targetNormalized = Mathf.Clamp01(lost / range);
    }

    public void SetLoop(bool loop)
    {
        if (!_instance.isValid() || !_hasLoopParam)
            return;

        _instance.setParameterByID(_loopParamId, loop ? 1f : 0f);
    }

    public void ExitBossMusicToPrevious(bool fadeOutPrevious = true)
    {
        if (!_bossMode || !_hasPreBossEvent)
            return;
        
        SwitchMusic(_preBossEvent, isBossMusic: false, fadeOutPrevious);
    }

    private void Update()
    {
        if (!_hasGlobalParams)
        {
            _paramRetryTimer -= Time.unscaledDeltaTime;
            if (_paramRetryTimer <= 0f)
            {
                _paramRetryTimer = ParamRetryInterval;
                CacheGlobalParameters();
            }
        }

        if (!_instance.isValid() || !_hasGlobalParams) return;

        if (!_bossMode)
        {
            if (_decayDelayTimer > 0f)
            {
                _decayDelayTimer -= Time.deltaTime;
            }
            else
            {
                _targetNormalized = Mathf.MoveTowards(_targetNormalized, idleFloor, decayPerSecond * Time.deltaTime);
            }
        }

        _currentNormalized = Mathf.MoveTowards(_currentNormalized, _targetNormalized, smoothSpeed * Time.deltaTime);
        float actualValue = Mathf.Lerp(_intensityMin, _intensityMax, _currentNormalized);
        RuntimeManager.StudioSystem.setParameterByID(_intensityParamId, actualValue);
    }

    public void SetLocalParameterLabel(string parameterName, string label)
    {
        if (string.IsNullOrEmpty(parameterName) || string.IsNullOrEmpty(label))
            return;

        _localParameterLabels[parameterName] = label;

        if (_instance.isValid())
            _instance.setParameterByNameWithLabel(parameterName, label);
    }

    public void ClearLocalParameters() => _localParameterLabels.Clear();

    private void ApplyStoredLocalParameters(EventInstance inst)
    {
        foreach (KeyValuePair<string, string> pair in _localParameterLabels)
            inst.setParameterByNameWithLabel(pair.Key, pair.Value);
    }
}

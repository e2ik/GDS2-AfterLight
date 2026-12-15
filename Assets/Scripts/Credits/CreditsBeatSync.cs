using System.Collections;
using System.Collections.Generic;
using FMODUnity;
using UnityEngine;

// FMOD beat-clock for the credits screen: hooks the music timeline and exposes beat timing.
public class CreditsBeatSync
{
    private readonly CreditsScreen owner;

    public CreditsBeatSync(CreditsScreen owner)
    {
        this.owner = owner;
    }

    private struct BeatEvent
    {
        public System.IntPtr instance;
        public int beat;
        public int beatsPerBar;
        public float tempo;
        public double stamp;
    }

    private static readonly System.Diagnostics.Stopwatch BeatClock = System.Diagnostics.Stopwatch.StartNew();
    private static readonly Queue<BeatEvent> PendingBeats = new Queue<BeatEvent>();
    private static readonly object BeatLock = new object();
    private static readonly FMOD.Studio.EVENT_CALLBACK BeatCallback = OnBeatCallback;

    private FMOD.Studio.EventInstance musicInstance;
    private bool beatHooked;
    private int beatCount;
    private int beatInBar;
    private float lastBeatTime = float.NegativeInfinity;
    private float musicTempo;
    private int musicBeatsPerBar = 4;
    private float audioLatency;
    private float nextHookAttempt;

    public float BeatLength => musicTempo > 0f ? 60f / musicTempo : 0f;
    public bool BeatActive => beatHooked && Time.unscaledTime - lastBeatTime < 3f;
    public bool BeatTiming => owner.SyncToBeat && owner.TypeToBeat && BeatActive && musicTempo > 0f;
    public float ChainedLineStart { get; set; } = -1f;

    [AOT.MonoPInvokeCallback(typeof(FMOD.Studio.EVENT_CALLBACK))]
    private static FMOD.RESULT OnBeatCallback(FMOD.Studio.EVENT_CALLBACK_TYPE type, System.IntPtr instancePtr, System.IntPtr parameterPtr)
    {
        try
        {
            if (type == FMOD.Studio.EVENT_CALLBACK_TYPE.TIMELINE_BEAT)
            {
                var props = (FMOD.Studio.TIMELINE_BEAT_PROPERTIES)System.Runtime.InteropServices.Marshal.PtrToStructure(parameterPtr, typeof(FMOD.Studio.TIMELINE_BEAT_PROPERTIES));
                BeatEvent evt = new BeatEvent { instance = instancePtr, beat = props.beat, beatsPerBar = props.timesignatureupper, tempo = props.tempo, stamp = BeatClock.Elapsed.TotalSeconds };
                lock (BeatLock) PendingBeats.Enqueue(evt);
            }
        }
        catch (System.Exception)
        {
        }

        return FMOD.RESULT.OK;
    }

    public void TryHookMusic()
    {
        if (!owner.SyncToBeat || owner.BeatSyncSuspended || beatHooked || owner.CreditsMusic.IsNull || Time.unscaledTime < nextHookAttempt) return;
        nextHookAttempt = Time.unscaledTime + 0.2f;

        FMOD.Studio.EventDescription description;
        try
        {
            description = RuntimeManager.GetEventDescription(owner.CreditsMusic);
        }
        catch (System.Exception)
        {
            return;
        }

        if (!description.isValid() || description.getInstanceList(out FMOD.Studio.EventInstance[] instances) != FMOD.RESULT.OK) return;

        for (int i = instances.Length - 1; i >= 0; i--)
        {
            if (!instances[i].isValid() || instances[i].getPlaybackState(out FMOD.Studio.PLAYBACK_STATE state) != FMOD.RESULT.OK) continue;
            if (state != FMOD.Studio.PLAYBACK_STATE.PLAYING && state != FMOD.Studio.PLAYBACK_STATE.STARTING) continue;

            musicInstance = instances[i];
            musicInstance.setCallback(BeatCallback, FMOD.Studio.EVENT_CALLBACK_TYPE.TIMELINE_BEAT);
            beatHooked = true;
            beatCount = 0;
            beatInBar = 0;
            audioLatency = owner.CompensateAudioLatency ? MeasureAudioLatency() : 0f;
            if (owner.DebugBeats) Debug.Log("[Credits] Listening to credits music beats", owner);
            return;
        }
    }

    private static float MeasureAudioLatency()
    {
        if (RuntimeManager.CoreSystem.getDSPBufferSize(out uint bufferLength, out int bufferCount) != FMOD.RESULT.OK) return 0f;
        if (RuntimeManager.CoreSystem.getSoftwareFormat(out int sampleRate, out FMOD.SPEAKERMODE _, out int _) != FMOD.RESULT.OK || sampleRate <= 0) return 0f;
        return (float)bufferLength * bufferCount / sampleRate;
    }

    public float NextBeatTime(float after, CreditsScreen.BeatUnit unit)
    {
        float length = BeatLength;
        if (length <= 0f) return after;

        int steps = Mathf.Max(0, Mathf.CeilToInt((after - lastBeatTime) / length - 0.001f));
        if (unit == CreditsScreen.BeatUnit.Bar && musicBeatsPerBar > 0)
        {
            int position = (beatInBar - 1 + steps) % musicBeatsPerBar;
            if (position != 0) steps += musicBeatsPerBar - position;
        }

        return lastBeatTime + steps * length;
    }

    public void UnhookMusic()
    {
        if (beatHooked && musicInstance.isValid()) musicInstance.setCallback(null, FMOD.Studio.EVENT_CALLBACK_TYPE.ALL);
        musicInstance.clearHandle();
        beatHooked = false;
        lastBeatTime = float.NegativeInfinity;
        lock (BeatLock) PendingBeats.Clear();
    }

    public void ProcessBeats()
    {
        while (true)
        {
            BeatEvent evt;
            lock (BeatLock)
            {
                if (PendingBeats.Count == 0) return;
                evt = PendingBeats.Dequeue();
            }

            if (!beatHooked || evt.instance != musicInstance.handle) continue;

            beatCount++;
            beatInBar = evt.beat;
            if (evt.tempo > 0f) musicTempo = evt.tempo;
            if (evt.beatsPerBar > 0) musicBeatsPerBar = evt.beatsPerBar;
            float age = (float)(BeatClock.Elapsed.TotalSeconds - evt.stamp);
            lastBeatTime = Time.unscaledTime - age + audioLatency + owner.BeatOffset;
            if (owner.DebugBeats) Debug.Log($"[Credits] Beat {evt.beat}/{evt.beatsPerBar}", owner);
        }
    }

    public IEnumerator WaitForBeat()
    {
        ChainedLineStart = -1f;
        if (!owner.SyncToBeat || owner.IsSkipping || !BeatActive || musicTempo <= 0f) yield break;

        float target = NextBeatTime(Time.unscaledTime, owner.SyncUnit);
        if (target - Time.unscaledTime > owner.MaxBeatWait) yield break;

        while (!owner.IsSkipping && Time.unscaledTime < target) yield return null;
        ChainedLineStart = target;
    }
}
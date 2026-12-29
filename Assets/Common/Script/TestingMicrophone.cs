using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class TestingMicrophone : MonoBehaviour
{
  [Header("UI Buttons")]
  public Button startRecordingButton;
  public Button stopRecordingButton;
  public Button playRecordingButton;

  [Header("Audio Visualization")]
  public Transform audioBars;
  public int numberOfBars = 10;

  [Header("Settings")]
  public int recordingLength = 300; // Max recording length in seconds
  public int sampleRate = 44100;

  // Recording state
  private AudioClip recording;
  private AudioSource audioSource;
  private bool isRecording = false;
  private bool isPlaying = false;
  private bool isPreparingRecording = false;
  private int recordingFrequency;
  private string microphoneDeviceName;

  void Start()
  {
    // Setup AudioSource
    audioSource = gameObject.AddComponent<AudioSource>();
    audioSource.playOnAwake = false;
    audioSource.loop = false;

    // Initialize audio bars
    InitializeAudioBars();

    // Set initial button states
    UpdateButtonStates();
  }

  void Update()
  {
    if (isRecording)
    {
      UpdateAudioBarsFromMicrophone();
    }
    else if (isPlaying && audioSource.isPlaying)
    {
      UpdateAudioBarsFromPlayback();
    }
    else if (isPlaying && !audioSource.isPlaying)
    {
      isPlaying = false;
      ResetAudioBars();
      UpdateButtonStates();
    }
  }

  private void InitializeAudioBars()
  {
    if (audioBars == null || audioBars.childCount == 0)
    {
      Debug.LogWarning("Audio bars not assigned in inspector.");
      return;
    }

    // Use the assigned audio bars
    numberOfBars = audioBars.childCount;
  }

  public void StartRecording()
  {
    if (isRecording || isPreparingRecording)
    {
      Debug.LogWarning("Already recording.");
      return;
    }

    StartCoroutine(StartRecordingRoutine());
  }

  private IEnumerator StartRecordingRoutine()
  {
    isPreparingRecording = true;
    UpdateButtonStates();

    bool permissionGranted = false;
    yield return StartCoroutine(Utils.EnsureMicrophonePermission(granted => permissionGranted = granted));

    if (!permissionGranted)
    {
      isPreparingRecording = false;
      Debug.LogWarning("Microphone permission was denied.");
      UpdateButtonStates();
      yield break;
    }

    microphoneDeviceName = Utils.GetDefaultMicrophoneDeviceName();
    if (string.IsNullOrEmpty(microphoneDeviceName))
    {
      isPreparingRecording = false;
      Debug.LogWarning("No microphone device found.");
      UpdateButtonStates();
      yield break;
    }

    recordingFrequency = Utils.ResolveMicrophoneFrequency(sampleRate, microphoneDeviceName);

    AudioClip startedClip = null;
    yield return StartCoroutine(Utils.StartMicrophoneWhenReady(
      microphoneDeviceName,
      recordingLength,
      recordingFrequency,
      clip => startedClip = clip,
      () => Debug.LogWarning("Microphone did not start after permission was granted.")));

    isPreparingRecording = false;
    if (startedClip == null)
    {
      UpdateButtonStates();
      yield break;
    }

    recording = startedClip;
    isRecording = true;

    Debug.Log($"Recording started at {recordingFrequency}Hz");
    UpdateButtonStates();
  }

  public void StopRecording()
  {
    if (!isRecording || recording == null)
    {
      Debug.LogWarning("No active recording to stop.");
      return;
    }

    // Get position before ending
    int position = Microphone.GetPosition(microphoneDeviceName);
    Microphone.End(microphoneDeviceName);
    isRecording = false;

    if (position <= 0)
    {
      Debug.LogWarning("No audio was recorded.");
      recording = null;
      UpdateButtonStates();
      return;
    }

    // Trim the recording to actual length
    int sampleCount = position;
    float[] data = new float[sampleCount * recording.channels];
    recording.GetData(data, 0);

    AudioClip trimmedClip = AudioClip.Create("Recording", sampleCount, recording.channels, recording.frequency, false);
    trimmedClip.SetData(data, 0);
    recording = trimmedClip;

    float duration = (float)sampleCount / recording.frequency;
    Debug.Log($"Recording stopped. Duration: {duration:F2} seconds");

    ResetAudioBars();
    UpdateButtonStates();
  }

  public void PlayRecording()
  {
    if (recording == null)
    {
      Debug.LogWarning("No recording to play.");
      return;
    }

    if (audioSource.isPlaying)
    {
      audioSource.Stop();
      isPlaying = false;
      ResetAudioBars();
    }
    else
    {
      audioSource.clip = recording;
      audioSource.Play();
      isPlaying = true;
      Debug.Log("Playing recording...");
    }

    UpdateButtonStates();
  }

  public void SaveRecording(string filename = "recording")
  {
    if (recording == null)
    {
      Debug.LogWarning("No recording to save.");
      return;
    }

    SavWav.Save(filename, recording);
    Debug.Log("Recording saved.");
  }

  private void UpdateAudioBarsFromMicrophone()
  {
    if (audioBars == null || recording == null) return;

    int position = Microphone.GetPosition(microphoneDeviceName);
    if (position <= 0) return;

    // Get recent samples for visualization
    int sampleWindow = 256;
    int startPosition = Mathf.Max(0, position - sampleWindow);
    float[] samples = new float[sampleWindow];

    if (startPosition + sampleWindow <= recording.samples)
    {
      recording.GetData(samples, startPosition);
    }

    // Calculate RMS for each bar segment
    int samplesPerBar = sampleWindow / numberOfBars;
    for (int i = 0; i < numberOfBars && i < audioBars.childCount; i++)
    {
      float sum = 0f;
      for (int j = 0; j < samplesPerBar; j++)
      {
        int index = i * samplesPerBar + j;
        if (index < samples.Length)
        {
          sum += samples[index] * samples[index];
        }
      }
      float rms = Mathf.Sqrt(sum / samplesPerBar);
      float normalizedLevel = Mathf.Clamp01(rms * 5f); // Amplify for visibility

      SetBarHeight(audioBars.GetChild(i).gameObject, normalizedLevel);
    }
  }

  private void UpdateAudioBarsFromPlayback()
  {
    if (audioBars == null || !audioSource.isPlaying) return;

    // Get output data for amplitude visualization (not spectrum)
    float[] samples = new float[256];
    audioSource.GetOutputData(samples, 0);

    int samplesPerBar = samples.Length / numberOfBars;
    for (int i = 0; i < numberOfBars && i < audioBars.childCount; i++)
    {
      float sum = 0f;
      for (int j = 0; j < samplesPerBar; j++)
      {
        int index = i * samplesPerBar + j;
        if (index < samples.Length)
        {
          sum += samples[index] * samples[index];
        }
      }
      float rms = Mathf.Sqrt(sum / samplesPerBar);
      float normalizedLevel = Mathf.Clamp01(rms * 5f); // Amplify for visibility

      SetBarHeight(audioBars.GetChild(i).gameObject, normalizedLevel);
    }
  }

  private void SetBarHeight(GameObject bar, float normalizedHeight)
  {
    if (bar == null) return;

    RectTransform rt = bar.GetComponent<RectTransform>();
    if (rt != null)
    {
      // Set pivot and anchor to bottom so bar scales upward from bottom
      rt.pivot = new Vector2(0.5f, 0f);
      rt.anchorMin = new Vector2(rt.anchorMin.x, 0f);
      rt.anchorMax = new Vector2(rt.anchorMax.x, 0f);

      // Set height based on normalized level (minimum scale to keep bar visible)
      float minScale = 0.1f;
      float targetScale = Mathf.Lerp(minScale, 1f, normalizedHeight);
      rt.localScale = new Vector3(rt.localScale.x, targetScale, rt.localScale.z);
    }
  }

  private void ResetAudioBars()
  {
    if (audioBars == null) return;

    for (int i = 0; i < audioBars.childCount; i++)
    {
      SetBarHeight(audioBars.GetChild(i).gameObject, 0f);
    }
  }

  private void UpdateButtonStates()
  {
    if (startRecordingButton != null)
      startRecordingButton.interactable = !isRecording && !isPreparingRecording;
    if (stopRecordingButton != null)
      stopRecordingButton.interactable = isRecording;
    if (playRecordingButton != null)
      playRecordingButton.interactable = !isRecording && !isPreparingRecording && recording != null;
  }
}

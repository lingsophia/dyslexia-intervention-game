using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;
using System.Linq;

public class Pitch_Match : LevelBehaviour
{
  public AudioSource audioSource;
  public TextMeshProUGUI questionText;
  public GameObject spotLight, stick, confirmBtn, ansText;
  public Transform[] cupsRows;
  public Feedback feedback;
  public CompleteModal modal;

  private int qNum = 1, AnsIdx = -1, selectedIdx = -1;
  private bool allowInput = false;
  private bool isFreeMode = false;
  private HashSet<string> askedQuestions = new HashSet<string>();

  // Level Settings
  private List<AudioClip> clips = new List<AudioClip>();
  private List<string> clipNames = new List<string> { "E3", "F3", "Fs3", "G3", "Gs3", "A3", "As3", "B3", "C4", "Cs4", "D4", "Ds4" };
  private List<float> clipTime = new List<float> { 2, 1.5f, 1, 0.5f };
  private List<Question> questions = new List<Question>();
  private Question currentQuestion;

  private sealed class Question
  {
    public int noteIndex;
    public int level;
  }

  // Backend Answer Data
  private float qStartTime, totalTime = 0f;
  private int score = 0;
  private JObject answerData = new JObject();
  private AdaptiveIrtRuntimeBridge adaptiveIrt;

  protected override void Start()
  {
    base.Start();
    // Load audio clips
    foreach (string name in clipNames)
    {
      AudioClip clip = Resources.Load<AudioClip>("Pitch_Match/" + name);
      if (clip != null)
        clips.Add(clip);
      else
        Debug.LogError("Failed to load audio clip: " + name);
    }

    adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
  }

  protected override void StartGame()
  {
    isFreeMode = LevelManager.Instance.isFreeMode;
    BuildSessionQuestions();
    SelectCurrentQuestion();

    SetBackendData(new JObject
    {
      { "completed", false },
      { "maxScore", questions.Count },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
    StartCoroutine(PlayAnsAudio());
  }

  private void BuildSessionQuestions()
  {
    questions.Clear();
    askedQuestions.Clear();
    int sessionLevel = isFreeMode
      ? 1
      : Mathf.Clamp(LevelManager.Instance.level + 1, 1, clipTime.Count);
    foreach (int noteIndex in Enumerable.Range(0, clipNames.Count))
      questions.Add(new Question { noteIndex = noteIndex, level = sessionLevel });

    Shuffle(questions);
  }

  private void Shuffle<T>(IList<T> items)
  {
    for (int i = items.Count - 1; i > 0; i--)
    {
      int randomIndex = UnityEngine.Random.Range(0, i + 1);
      (items[i], items[randomIndex]) = (items[randomIndex], items[i]);
    }
  }

  private IEnumerator PlayAnsAudio()
  {
    allowInput = false;
    // Small delay before starting question
    yield return new WaitForSeconds(1f);

    questionText.text = isFreeMode
      ? $"第 {qNum} 題"
      : $"第 {qNum} / {questions.Count} 題";
    selectedIdx = -1;
    AnsIdx = currentQuestion.noteIndex;
    Debug.Log("Playing answer audio, AnsIdx: " + AnsIdx);
    audioSource.clip = clips[AnsIdx];
    spotLight.SetActive(true);
    // Play clip 3 times
    for (int i = 0; i < 3; i++)
    {
      stick.SetActive(true);
      audioSource.volume = 1f; // Ensure volume is reset in case previous clip was still fading out
      audioSource.Play();
      float playTime = clipTime[currentQuestion.level - 1];
      float fadeStart = playTime - 0.5f;
      if (fadeStart > 0)
      {
        yield return new WaitForSeconds(fadeStart);
        StartCoroutine(StopAudio());
        yield return new WaitForSeconds(0.5f);
      }
      else
      {
        yield return new WaitForSeconds(playTime);
        yield return StopAudio();
      }
      yield return new WaitForSeconds(0.5f);

      stick.SetActive(false);
    }
    spotLight.SetActive(false);
    allowInput = true;
    qStartTime = Time.time;
  }


  private IEnumerator PlayAudio(int idx)
  {
    allowInput = false;
    audioSource.clip = clips[idx];
    audioSource.volume = 1f; // Ensure volume is reset in case previous clip was still fading out
    audioSource.Play();
    yield return new WaitForSeconds(0.75f);
    yield return StopAudio();
    yield return new WaitForSeconds(0.25f); // Gap between clips, also allow time for fade out
    allowInput = true;
  }

  private IEnumerator StopAudio()
  {
    float startVolume = audioSource.volume;
    float fadeTime = 0.2f;
    int steps = 20;
    float stepTime = fadeTime / steps;
    for (int i = 1; i <= steps; i++)
    {
      audioSource.volume = Mathf.Lerp(startVolume, 0f, (float)i / steps);
      yield return new WaitForSeconds(stepTime);
    }
    yield return new WaitForSeconds(0.1f);
    audioSource.Stop();
    audioSource.volume = 1f; // Reset volume
  }

  // This is called by Cup_Image, with a number set in the Button OnClick event
  public void ClickCup(int idx)
  {
    if (!allowInput) return;
    allowInput = false;
    // Prevent multiple clicks showing at the same time
    CancelInvoke("StopClickCupAnim");
    StopClickCupAnim();

    // Check if ans is not empty, if not, add previous answer data to backend before overwriting
    // This is to allow saving score when clicked ConfirmAns
    if (answerData.ContainsKey("qNum"))
      AddBackendResult(answerData, false);

    answerData = new JObject
    {
      { "qNum" , qNum },
      { "userChoice", clipNames[idx] },
      { "correctChoice", clipNames[AnsIdx] },
      { "diff", idx - AnsIdx },
      { "time", Time.time - qStartTime },
      { "score", 0 }
    };

    // Remove outline from previous selection
    if (selectedIdx != -1)
      cupsRows[selectedIdx < 6 ? 0 : 1].GetChild(selectedIdx % 6).Find("Outline").gameObject.SetActive(false);

    // Allow user to confirm after choosing
    selectedIdx = idx;
    confirmBtn.SetActive(true);

    // Play cup click animation and audio
    Transform cup = cupsRows[idx < 6 ? 0 : 1].GetChild(idx % 6);
    cup.Find("Outline").gameObject.SetActive(true);
    cup.Find("Stick").gameObject.SetActive(true);

    Invoke("StopClickCupAnim", 1.0f);
    StopAllCoroutines();
    StartCoroutine(PlayAudio(idx));
  }

  private void StopClickCupAnim()
  {
    if (selectedIdx == -1) return;
    Transform cup = cupsRows[selectedIdx < 6 ? 0 : 1].GetChild(selectedIdx % 6);
    cup.Find("Stick").gameObject.SetActive(false);
  }

  public void ConfirmAns()
  {
    StartCoroutine(StopAudio());
    allowInput = false;
    // Remove outline from previous selection
    if (selectedIdx != -1)
      cupsRows[selectedIdx < 6 ? 0 : 1].GetChild(selectedIdx % 6).Find("Outline").gameObject.SetActive(false);

    answerData["score"] = selectedIdx == AnsIdx ? 1 : -1;
    string itemId = BuildAdaptiveItemId(new[] { currentQuestion.level.ToString(), AnsIdx.ToString() });
    askedQuestions.Add(itemId);
    if (adaptiveIrt != null)
      adaptiveIrt.RecordResponse(
        itemId,
        selectedIdx == AnsIdx ? 1 : -1,
        Time.time - qStartTime,
        GameName);
    AddBackendResult(answerData, false);
    answerData = new JObject(); // Clear answerData after adding to backend
    RecordFreeModeQuestion();

    totalTime += Time.time - qStartTime;
    confirmBtn.SetActive(false);

    // Show feedback
    if (selectedIdx == AnsIdx)
    {
      score += 1;
      feedback.Show(true);
      NextQuestion();
    }
    else
    {
      feedback.Show(false);
      StopAllCoroutines();
      allowInput = false;

      StartCoroutine(ShowCorrectAns());
    }
  }

  private IEnumerator ShowCorrectAns()
  {
    yield return StopAudio();
    ansText.SetActive(true);
    yield return new WaitForSeconds(1.25f);

    audioSource.clip = clips[AnsIdx];

    spotLight.SetActive(true);
    stick.SetActive(true);

    audioSource.volume = 1f; // Ensure volume is reset in case previous clip was still fading out
    audioSource.Play();
    yield return new WaitForSeconds(0.75f);
    yield return StopAudio();
    yield return new WaitForSeconds(0.5f);

    spotLight.SetActive(false);
    stick.SetActive(false);

    Transform correctCup = cupsRows[AnsIdx < 6 ? 0 : 1].GetChild(AnsIdx % 6);
    correctCup.Find("Outline").gameObject.SetActive(true);
    correctCup.Find("Stick").gameObject.SetActive(true);

    audioSource.Play();
    yield return new WaitForSeconds(0.75f);
    yield return StopAudio();
    yield return new WaitForSeconds(0.5f);

    correctCup.Find("Outline").gameObject.SetActive(false);
    correctCup.Find("Stick").gameObject.SetActive(false);
    ansText.SetActive(false);

    yield return new WaitForSeconds(0.5f);
    NextQuestion();
  }

  private void NextQuestion()
  {
    qNum += 1;
    if (!isFreeMode && qNum > questions.Count)
    {
      modal.ShowText((float)score / questions.Count);

      SetBackendData(new JObject
      {
        { "completed", true },
        { "totalScore", score },
        { "totalTime", totalTime },
      });

      SendBackendData(!isFreeMode);
      return;
    }
    if (isFreeMode && askedQuestions.Count == questions.Count)
    {
      // Start another free-play pass only after every note has appeared once.
      askedQuestions.Clear();
      Shuffle(questions);
    }
    SelectCurrentQuestion();
    StopAllCoroutines();
    StartCoroutine(PlayAnsAudio());
  }

  private void SelectCurrentQuestion()
  {
    Question fallbackQuestion = questions.FirstOrDefault(
      question => !askedQuestions.Contains(BuildAdaptiveItemId(
        new[] { question.level.ToString(), question.noteIndex.ToString() })));
    if (fallbackQuestion == null)
      throw new System.InvalidOperationException("Pitch_Match has no unanswered question to select.");

    if (adaptiveIrt == null)
    {
      currentQuestion = fallbackQuestion;
      return;
    }

    // These 12 notes are the complete bank for the selected level; let IRT choose among unseen notes.
    string[][] remainingRows = questions
      .Where(question => !askedQuestions.Contains(BuildAdaptiveItemId(
        new[] { question.level.ToString(), question.noteIndex.ToString() })))
      .Select(question => new[] { question.level.ToString(), question.noteIndex.ToString() })
      .ToArray();
    AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
      GameName,
      fallbackQuestion.level,
      0,
      remainingRows.Length,
      remainingRows,
      BuildAdaptiveItemId,
      GameName);

    currentQuestion = decision == null
      ? fallbackQuestion
      : questions.FirstOrDefault(question =>
        BuildAdaptiveItemId(new[] { question.level.ToString(), question.noteIndex.ToString() }) == decision.itemId)
        ?? fallbackQuestion;
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 2) return "";
    int index;
    if (!int.TryParse(row[1], out index) || index < 0 || index >= clipNames.Count) return "";
    return $"{GameName}::L{row[0]}::{index + 1}.{clipNames[index]}";
  }
}

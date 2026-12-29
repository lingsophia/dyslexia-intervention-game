using UnityEngine;
using Random = UnityEngine.Random;
using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using TMPro;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class Pitch_Dis : LevelBehaviour
{
  private const int DifficultyCount = 4;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public AudioSource audioSource;
  public TextMeshProUGUI questionText;
  public GameObject sameBtn, diffBtn, spotLight_L, spotLight_R;
  public Animation Bell_L, Bell_R;
  public Feedback feedback;
  public CompleteModal modal;
  public Avatar avatar;

  private int qNum = 1, correctCount = 0;
  private float qStartTime, totalTime = 0f;
  private bool isFreeMode = false;

  private Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
  private List<Question> questions = new List<Question>();
  private HashSet<string> askedQuestions = new HashSet<string>();
  private AdaptiveIrtRuntimeBridge adaptiveIrt;

  private sealed class Question
  {
    public string[] row;
    public int level;
  }

  protected override void Start()
  {
    base.Start();
    List<string> clipNames = new List<string> { "A3", "Cs4", "F3" };
    List<string> clipPitch = new List<string> { "10", "25", "35", "50" };
    foreach (string name in clipNames)
    {
      foreach (string pitch in clipPitch)
      {
        AudioClip clip = Resources.Load<AudioClip>($"Pitch_Dis/Audio/{name}-{pitch}");
        if (clip != null)
          clips.Add($"{name}-{pitch}", clip);
        else
          Debug.LogError("Failed to load audio clip: " + name + "-" + pitch);

        clip = Resources.Load<AudioClip>($"Pitch_Dis/Audio/{name}+{pitch}");
        if (clip != null)
          clips.Add($"{name}+{pitch}", clip);
        else
          Debug.LogError("Failed to load audio clip: " + name + "+" + pitch);
      }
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
      { "maxScore", isFreeMode ? questions.Count : ChallengeQuestionCount },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
    avatar.Set("suits", "pitch_clothes");
    StartCoroutine(PlayAudio());
  }

  private void BuildSessionQuestions()
  {
    questions.Clear();
    askedQuestions.Clear();
    string[][] rows = JsonConvert.DeserializeObject<string[][]>(LoadJson("Pitch_Dis/Data"));
    if (rows == null
      || rows.Length == 0
      || rows.Length % DifficultyCount != 0
      || rows.Any(row => row == null || row.Length < 4))
      throw new System.InvalidOperationException("Pitch_Dis/Data.json must contain four equally sized difficulty banks.");

    // Data.json keeps the former L1-L4 banks in order, so each contiguous block retains its IRT level.
    int questionsPerDifficulty = rows.Length / DifficultyCount;
    for (int index = 0; index < rows.Length; index++)
    {
      questions.Add(new Question
      {
        row = rows[index],
        level = index / questionsPerDifficulty + 1
      });
    }

    Shuffle(questions);
  }

  private void Shuffle<T>(IList<T> items)
  {
    for (int i = items.Count - 1; i > 0; i--)
    {
      int randomIndex = Random.Range(0, i + 1);
      (items[i], items[randomIndex]) = (items[randomIndex], items[i]);
    }
  }

  private IEnumerator PlayAudio()
  {
    Question currentQuestion = questions[CurrentQuestionIndex];

    yield return new WaitForSeconds(1f);

    // Change question text
    questionText.text = isFreeMode
      ? $"第 {qNum} 題"
      : $"第 {qNum} / {ChallengeQuestionCount} 題";

    spotLight_L.SetActive(true);
    Bell_L.Play();
    audioSource.clip = clips[currentQuestion.row[0]];
    audioSource.Play();
    yield return new WaitForSeconds(2f);
    spotLight_L.SetActive(false);
    Bell_L.Stop();

    yield return new WaitForSeconds(1.5f);

    spotLight_R.SetActive(true);
    Bell_R.Play();
    audioSource.clip = clips[currentQuestion.row[1]];
    audioSource.Play();
    yield return new WaitForSeconds(2f);
    spotLight_R.SetActive(false);
    Bell_R.Stop();

    sameBtn.SetActive(true);
    diffBtn.SetActive(true);
    qStartTime = Time.time;
  }

  public void ClickAnswer(bool isSame)
  {
    sameBtn.SetActive(false);
    diffBtn.SetActive(false);

    Question currentQuestion = questions[CurrentQuestionIndex];
    bool correctAns = String.Compare(currentQuestion.row[3], "Same") == 0;

    AddBackendResult(new JObject
    {
      { "userChoice", isSame ? "Same" : "Diff" },
      { "correctChoice", currentQuestion.row[3] },
      { "score", isSame == correctAns ? 1 : 0 },
      { "time", Time.time - qStartTime },
      { "diff", currentQuestion.row[2]},
      { "clip1", currentQuestion.row[0]},
      { "clip2", currentQuestion.row[1]}
    });
    totalTime += Time.time - qStartTime;
    string itemId = BuildAdaptiveItemId(currentQuestion.row);
    askedQuestions.Add(itemId);
    if (adaptiveIrt != null)
      adaptiveIrt.RecordResponse(itemId, isSame == correctAns ? 1 : -1, Time.time - qStartTime, GameName);

    if (isSame == correctAns)
    {
      correctCount++;
      feedback.Show(true);
    }
    else
      feedback.Show(false);

    qNum += 1;
    if (!isFreeMode && qNum > ChallengeQuestionCount)
    {
      modal.ShowText((float)correctCount / ChallengeQuestionCount);

      SetBackendData(new JObject
      {
        { "completed", true },
        { "totalScore", correctCount },
        { "totalTime", totalTime }
      });
      SendBackendData(!isFreeMode);
      return;
    }
    if (isFreeMode && askedQuestions.Count == questions.Count)
    {
      // Free play starts another shuffled pass only after every bank item was presented once.
      askedQuestions.Clear();
      Shuffle(questions);
    }
    SelectCurrentQuestion();
    StartCoroutine(PlayAudio());
  }

  private void SelectCurrentQuestion()
  {
    int currentQuestionIndex = CurrentQuestionIndex;
    Question fallbackQuestion = questions.FirstOrDefault(
      question => !askedQuestions.Contains(BuildAdaptiveItemId(question.row)));
    if (fallbackQuestion == null)
      throw new System.InvalidOperationException("Pitch_Dis has no unanswered question to select.");

    if (adaptiveIrt == null)
    {
      MoveQuestionToCurrent(fallbackQuestion, currentQuestionIndex);
      return;
    }

    // The bridge selects within one level at a time; compare each level's best prediction to the target.
    float bestDistance = float.MaxValue;
    int selectedLevel = fallbackQuestion.level;
    string selectedItemId = BuildAdaptiveItemId(fallbackQuestion.row);
    for (int level = 1; level <= DifficultyCount; level++)
    {
      string[][] levelRows = GetUnaskedRows(level);
      if (levelRows.Length == 0) continue;

      AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
        GameName,
        level,
        0,
        levelRows.Length,
        levelRows,
        BuildAdaptiveItemId,
        GameName);
      if (decision == null || string.IsNullOrEmpty(decision.itemId)) continue;

      float distance = Mathf.Abs(decision.predictedSuccess - TargetSuccessProbability);
      if (distance < bestDistance)
      {
        bestDistance = distance;
        selectedLevel = level;
        selectedItemId = decision.itemId;
      }
    }

    // Apply the selected level once more so the bridge records the next response against that level.
    string[][] selectedRows = GetUnaskedRows(selectedLevel);
    AdaptiveItemDecision selectedDecision = adaptiveIrt.ApplyToRows(
      GameName,
      selectedLevel,
      0,
      selectedRows.Length,
      selectedRows,
      BuildAdaptiveItemId,
      GameName);
    if (selectedDecision != null && !string.IsNullOrEmpty(selectedDecision.itemId))
      selectedItemId = selectedDecision.itemId;

    Question selectedQuestion = questions.FirstOrDefault(
      question => BuildAdaptiveItemId(question.row) == selectedItemId);
    if (selectedQuestion == null)
      selectedQuestion = fallbackQuestion;
    MoveQuestionToCurrent(selectedQuestion, currentQuestionIndex);
  }

  private string[][] GetUnaskedRows(int level)
  {
    return questions
      .Where(question => question.level == level && !askedQuestions.Contains(BuildAdaptiveItemId(question.row)))
      .Select(question => question.row)
      .ToArray();
  }

  private void MoveQuestionToCurrent(Question question, int currentQuestionIndex)
  {
    int selectedQuestionIndex = questions.IndexOf(question);
    if (selectedQuestionIndex >= 0 && selectedQuestionIndex != currentQuestionIndex)
      (questions[currentQuestionIndex], questions[selectedQuestionIndex]) = (questions[selectedQuestionIndex], questions[currentQuestionIndex]);
  }

  private int CurrentQuestionIndex => isFreeMode ? (qNum - 1) % questions.Count : qNum - 1;

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 3) return "";
    return $"{GameName}::{row[2]}::{row[0]}::{row[1]}";
  }
}

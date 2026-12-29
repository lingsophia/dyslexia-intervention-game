using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;

public class CompleteModal : MonoBehaviour
{
  private static PlayerJson guest => PlayerJson.Instance;

  [SerializeField] private Sprite fullStarSprite;
  [SerializeField] private Sprite halfStarSprite;
  [SerializeField] private Sprite emptyStarSprite;

  private void EnsureSpritesLoaded()
  {
    if (fullStarSprite == null) fullStarSprite = Resources.Load<Sprite>("common/star-icon");
    if (halfStarSprite == null) halfStarSprite = Resources.Load<Sprite>("common/star-half-yellow-icon");
    if (emptyStarSprite == null) emptyStarSprite = Resources.Load<Sprite>("common/star-line-yellow-icon");
  }

  public static float CalculateStarRating(int scoreInt)
  {
    if (scoreInt >= 100) return 5f;
    if (scoreInt < 10) return 0f;
     // 90-99: 4.5, 80-89: 4.0, 70-79: 3.5, ..., 10-19: 0.5
    return (scoreInt / 10) * 0.5f;

  }

  public void ShowText(float? score = null, float? time = null, bool noStars = false)
  {
    Debug.Log($"Showing modal with score: {score}, time: {time}");
    gameObject.SetActive(true);
    int scoreInt = 100;

    Transform timeText = transform.GetChild(0).Find("Content").Find("Time");
    if (time == null) timeText.gameObject.SetActive(false);
    else
    {
      timeText.GetChild(0).GetComponent<TextMeshProUGUI>().text = $"{Mathf.FloorToInt((time.Value / 60) % 60):00}:{Mathf.FloorToInt(time.Value % 60):00}.{Mathf.FloorToInt((time.Value * 1000) % 1000):000}";
      SetBest("times", time.Value);
    }

    Transform scoreText = transform.GetChild(0).Find("Content").Find("Score");
    if (score == null) scoreText.gameObject.SetActive(false);
    else
    {
      scoreInt = Mathf.Min(100, Mathf.Max(0, Mathf.CeilToInt(score.Value * 100)));
      scoreText.GetChild(0).GetComponent<TMPro.TextMeshProUGUI>().text = $"{scoreInt}%";

      SetBest("scores", score.Value);
    }

    Transform stars = transform.GetChild(0).Find("Stars");
    float starRating = CalculateStarRating(scoreInt);

    if (noStars)
    {
      if (stars != null) stars.gameObject.SetActive(false);
    }
    else
    {
      if (stars != null) stars.gameObject.SetActive(true);
      SetBest("stars", starRating);

      if (string.IsNullOrEmpty(guest["stars"])) guest["stars"] = "0";
      float currentTotalStars = 0f;
      float.TryParse(guest["stars"], NumberStyles.Float, CultureInfo.InvariantCulture, out currentTotalStars);
      guest["stars"] = (currentTotalStars + starRating).ToString(CultureInfo.InvariantCulture);
    }

    StartCoroutine(ShowModal(noStars ? null : stars, starRating));
  }

  private void SetBest(string key, float value)
  {
    string keyStr = $"{LevelManager.Instance.gameName}_{key}";
    List<string> arr = string.IsNullOrEmpty(guest[keyStr]) ? new List<string>() : guest[keyStr].Split(',').ToList();

    while (arr.Count <= LevelManager.Instance.level) arr.Add("0");

    float currentVal = 0f;
    float.TryParse(arr[LevelManager.Instance.level], NumberStyles.Float, CultureInfo.InvariantCulture, out currentVal);
    arr[LevelManager.Instance.level] = Mathf.Max(currentVal, value).ToString(CultureInfo.InvariantCulture);
    guest[keyStr] = string.Join(",", arr);
  }

  private IEnumerator ShowModal(Transform stars, float starRating)
  {
    if (stars == null)
    {
      yield return new WaitForSeconds(1.2f);
      transform.GetChild(0).gameObject.SetActive(true);
      yield break;
    }

    EnsureSpritesLoaded();

    // Reset all 5 star slots to display empty star background, with filled overlay hidden
    for (int i = 0; i < 5; i++)
    {
      Transform slot = stars.Find($"Star ({i + 1})") ?? (i < stars.childCount ? stars.GetChild(i) : null);
      if (slot == null) continue;

      slot.gameObject.SetActive(true);
      Image baseImg = slot.GetComponent<Image>();
      if (baseImg != null && emptyStarSprite != null)
      {
        baseImg.sprite = emptyStarSprite;
        baseImg.preserveAspect = true;
      }

      if (slot.childCount > 0)
      {
        Transform fill = slot.GetChild(0);
        fill.gameObject.SetActive(false);
        Image fillImg = fill.GetComponent<Image>();
        if (fillImg != null) fillImg.preserveAspect = true;
      }
    }

    yield return new WaitForSeconds(1.2f);
    transform.GetChild(0).gameObject.SetActive(true);

    int fullStars = Mathf.FloorToInt(starRating);
    bool hasHalfStar = (starRating - fullStars) >= 0.5f;

    for (int i = 0; i < 5; i++)
    {
      Transform slot = stars.Find($"Star ({i + 1})") ?? (i < stars.childCount ? stars.GetChild(i) : null);
      if (slot == null || slot.childCount == 0) continue;

      Transform fill = slot.GetChild(0);
      Image fillImg = fill.GetComponent<Image>();

      if (i < fullStars)
      {
        if (fillImg != null && fullStarSprite != null) fillImg.sprite = fullStarSprite;
        fill.gameObject.SetActive(true);
        yield return new WaitForSeconds(0.4f);
      }
      else if (i == fullStars && hasHalfStar)
      {
        if (fillImg != null && halfStarSprite != null) fillImg.sprite = halfStarSprite;
        fill.gameObject.SetActive(true);
        yield return new WaitForSeconds(0.4f);
      }
    }
  }

  public void BackToMainMenu()
  {
    LevelManager.Instance.GoToScene("Stage");
  }
}
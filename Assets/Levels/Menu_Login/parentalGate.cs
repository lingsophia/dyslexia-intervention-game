using UnityEngine;
using TMPro;
using System.Collections.Generic;

// Parental gate, behaviour matching the intervention_game research version:
// four independent random digits 0-9 (repeats and leading zeros allowed) are
// shown as traditional Chinese financial numerals and the adult must type the
// corresponding Arabic digits. A fresh challenge is generated every time the
// gate opens, and nothing is persisted - it re-challenges on every open.
public class parentalGate : MonoBehaviour
{
    private int[] answer = new int[4];
    public TMPro.TMP_InputField codeInput;
    private List<string> digitToWord = new List<string> { "零", "壹", "貳", "參", "肆", "伍", "陸", "柒", "捌", "玖" };
    public TextMeshProUGUI instructionText;
    public GameObject contactUsPanel;
    public GameObject PICSPPSPanel;
    public TextMeshProUGUI errorText;

    void OnEnable()
    {
        GenerateChallenge();
    }

    private void GenerateChallenge()
    {
        List<string> words = new List<string>();
        for (int i = 0; i < answer.Length; i++)
        {
            answer[i] = Random.Range(0, 10);
            words.Add(digitToWord[answer[i]]);
        }
        instructionText.text = string.Join(" ", words);
        if (codeInput != null) codeInput.text = "";
        if (errorText != null) errorText.text = "";
    }

    public void OnSubmit()
    {
        if (codeInput == null) return;

        if (codeInput.text == string.Join("", answer))
        {
            if (errorText != null) errorText.text = "";
            contactUsPanel.SetActive(true);
        }
        else
        {
            errorText.text = "輸入不正確！";
            codeInput.text = "";
            GenerateChallenge();
        }
    }
}

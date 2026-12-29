using UnityEngine;
using System.Collections;
public class InputField : MonoBehaviour
{
  public GameObject placeholder;
  public TMPro.TMP_InputField inputField;

  public void OnDeselected()
  {
    placeholder.SetActive(inputField.text.Trim() == "");
  }
}

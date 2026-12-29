using UnityEngine;

public class Bottom_Btns : MonoBehaviour
{
  public Animation BottomBtns;

  private bool isBtnsOpen = false;

  public void ToggleBtns()
  {
    isBtnsOpen = !isBtnsOpen;
    BottomBtns?.Play(isBtnsOpen ? "Btns_Close" : "Btns_Open");
  }

  public void Logout()
  {
    LevelManager.Instance.Logout();
  }
}

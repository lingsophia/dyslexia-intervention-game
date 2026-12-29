using System.Collections;
using UnityEngine;
public class Trigger : MonoBehaviour
{
  public Rhythm_Rep rhythmRep;
  private void OnTriggerEnter2D(Collider2D other)
  {
    rhythmRep.Triggered(this, other.transform);
  }

  private void OnTriggerExit2D(Collider2D other)
  {
    rhythmRep.FailedTriggered(other.transform);
  }
}

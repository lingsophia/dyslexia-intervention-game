using UnityEngine;

public class ResetBtn : MonoBehaviour
{
    public GameObject rotatingIcon;
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }
    public void rotateIcon()
    {
        if (rotatingIcon != null)
        {
            StartCoroutine(RotateIcon());
        }
    }

    private System.Collections.IEnumerator RotateIcon()
    {
        float duration = 0.5f; // Time to complete the rotation
        float elapsed = 0f;
        while (elapsed < duration)
        {
            rotatingIcon.transform.Rotate(Vector3.forward, 360f * Time.deltaTime / duration);
            elapsed += Time.deltaTime;
            yield return null;
        }
    }
}
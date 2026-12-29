using UnityEngine;
using UnityEngine.UI;

public class FilpColorInPreview : MonoBehaviour
{
  private static Material alphaTintMat;

  void Start()
  {
    Image image = GetComponent<Image>();
    if (image == null)
      return;

    BackendEnv env = Api.Classify(Api.BasePath);
    if (env == BackendEnv.Preview)
      ApplyAlphaTint(image, new Color(0f, 1f, 0f));
    else if (env == BackendEnv.Local)
      ApplyAlphaTint(image, Color.black);
  }

  private static void ApplyAlphaTint(Image image, Color color)
  {
    if (alphaTintMat == null)
    {
      Shader shader = Shader.Find("UI/SpriteAlphaTint");
      if (shader != null)
        alphaTintMat = new Material(shader);
    }

    if (alphaTintMat != null)
      image.material = alphaTintMat;

    image.color = color;
  }
}

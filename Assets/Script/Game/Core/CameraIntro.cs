using System.Collections;
using UnityEngine;

// Opening shot: the camera starts zoomed out and slowly zooms in to its normal view, so players see
// the whole map before the 3-2-1. GameManager plays it.
public class CameraIntro : MonoBehaviour
{
    [Tooltip("Degrees added to the camera's normal field of view at the start. More is further zoomed out.")]
    [SerializeField, Min(0f)] private float extraFieldOfView = 15f;
    [Tooltip("Seconds the zoom takes.")]
    [SerializeField, Min(0.1f)] private float zoomTime = 5f;

    private Camera cam;
    private float normalFieldOfView;

    // GameManager calls this first, so the level is already zoomed out while the loading clouds part.
    public void ZoomOut()
    {
        cam = Camera.main;
        normalFieldOfView = cam.fieldOfView;
        cam.fieldOfView = normalFieldOfView + extraFieldOfView;
    }

    public IEnumerator Play()
    {
        for (float time = 0f; time < zoomTime; time += Time.deltaTime)
        {
            cam.fieldOfView = normalFieldOfView + Mathf.SmoothStep(extraFieldOfView, 0f, time / zoomTime);
            yield return null;
        }

        cam.fieldOfView = normalFieldOfView;
    }
}

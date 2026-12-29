using UnityEngine;
using UnityEngine.UI;

// The round sign floating over a station (Station Display.prefab). It shows one of two things: the
// icon of the material the station needs, while it has none, or a pie that drains while the station
// is worked. It copies the camera's rotation so it reads square-on from any shot.
public class StationDisplay : MonoBehaviour
{
    [SerializeField] private Station station;
    [Tooltip("Shown while the material is needed: its icon on a white circle.")]
    [SerializeField] private GameObject needsMaterial;
    [Tooltip("Shown while the station has a half-worked item on it.")]
    [SerializeField] private GameObject working;
    [Tooltip("Radial image that drains as the work gets done.")]
    [SerializeField] private Image workLeft;

    private void LateUpdate()
    {
        bool isWorking = station.HasItem && !station.IsDone && station.Progress01 > 0f;

        needsMaterial.SetActive(!station.IsStocked && !isWorking);
        working.SetActive(isWorking);
        if (isWorking)
            workLeft.fillAmount = 1f - station.Progress01;

        Camera cam = Camera.main;
        if (cam != null)
            transform.rotation = cam.transform.rotation;
    }
}

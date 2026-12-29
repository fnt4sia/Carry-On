using UnityEngine;
using UnityEngine.UI;

// The round signs floating behind a station (Station Display.prefab). They show what the station is
// still missing, its material and an item to work on, each until it's there, or a pie that drains
// while the station is worked. They copy the camera's rotation so they read square-on from any shot.
public class StationDisplay : MonoBehaviour
{
    [SerializeField] private Station station;
    [Tooltip("Shown while the material is needed: its icon on a white circle.")]
    [SerializeField] private GameObject needsMaterial;
    [Tooltip("Shown while the station has no item on it. Sits in the same row as the material's icon.")]
    [SerializeField] private GameObject needsItem;
    [Tooltip("Shown while the station has a half-worked item on it.")]
    [SerializeField] private GameObject working;
    [Tooltip("Radial image that drains as the work gets done.")]
    [SerializeField] private Image workLeft;

    private void LateUpdate()
    {
        bool isWorking = station.HasItem && !station.IsDone && station.Progress01 > 0f;

        needsMaterial.SetActive(!station.IsStocked);
        needsItem.SetActive(!station.HasItem);
        working.SetActive(isWorking);
        if (isWorking)
            workLeft.fillAmount = 1f - station.Progress01;

        Camera cam = Camera.main;
        if (cam != null)
            transform.rotation = cam.transform.rotation;
    }
}

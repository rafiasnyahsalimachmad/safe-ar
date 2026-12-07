using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Shows one of the five hologram prefabs under the hand anchor.</summary>
public sealed class HologramManager : MonoBehaviour
{
    [Serializable]
    private struct GesturePrefab
    {
        public string label;
        public GameObject prefab;
    }

    [SerializeField] private Transform handAnchor;
    [SerializeField] private GesturePrefab[] gesturePrefabs;
    [SerializeField] private Transform receivingZone;
    [SerializeField, Min(0.1f)] private float dropDistance = 0.55f;
    [SerializeField, Min(0f)] private float releasedBoxHoldSeconds = 4f;

    private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, GameObject> instances = new Dictionary<string, GameObject>();
    private GameObject droppedBox;
    private bool supplyReleased;
    private int releaseSequence;

    public string ActiveGesture { get; private set; } = string.Empty;
    public GameObject ActiveHologram { get; private set; }

    private void Awake()
    {
        if (handAnchor == null)
            handAnchor = transform;

        if (gesturePrefabs == null)
            return;

        foreach (GesturePrefab entry in gesturePrefabs)
        {
            if (entry.prefab == null || string.IsNullOrWhiteSpace(entry.label))
                continue;

            prefabs[entry.label.Trim().ToUpperInvariant()] = entry.prefab;
        }
    }

    public bool ShowGesture(string gestureLabel)
    {
        string label = Normalize(gestureLabel);
        if (supplyReleased && ActiveGesture == label)
            return true;

        if (!prefabs.TryGetValue(label, out GameObject prefab))
        {
            Debug.LogWarning("SAFE-AR: prefab hologram belum diatur untuk " + label);
            return false;
        }

        if (ActiveGesture == label && ActiveHologram != null && ActiveHologram.activeSelf)
            return true;

        HideAll();
        if (!instances.TryGetValue(label, out GameObject instance) || instance == null)
        {
            instance = Instantiate(prefab, handAnchor, false);
            instance.name = prefab.name;
            instances[label] = instance;
        }
        else
        {
            instance.transform.SetParent(handAnchor, false);
            instance.SetActive(true);
        }

        ActiveGesture = label;
        ActiveHologram = instance;
        return true;
    }

    public void HideAll()
    {
        if (ActiveHologram != null)
        {
            if (ActiveHologram == droppedBox && supplyReleased)
            {
                // A released box is physical scene content, not a hand-held hologram.
                StartCoroutine(RemoveDroppedBoxAfterDelay(droppedBox, releaseSequence));
            }
            else
            {
                if (ActiveGesture == "NEED_LOGISTICS")
                    ActiveHologram.SendMessage("ResetBox", SendMessageOptions.DontRequireReceiver);
                ActiveHologram.SetActive(false);
            }
        }

        ActiveHologram = null;
        ActiveGesture = string.Empty;
        supplyReleased = false;
    }

    /// <summary>Entry point for ReleaseButtonUI; forwards to Hikari's box controller.</summary>
    public void Release()
    {
        if (ActiveGesture != "NEED_LOGISTICS" || ActiveHologram == null || supplyReleased)
            return;

        if (receivingZone != null)
        {
            Vector3 boxPosition = ActiveHologram.transform.position;
            receivingZone.position = boxPosition + Vector3.down * dropDistance;
            receivingZone.gameObject.SetActive(true);
            receivingZone.SendMessage("ResetZone", SendMessageOptions.DontRequireReceiver);
        }
        else
            Debug.LogWarning("SAFE-AR: Receiving Zone belum dipasang di scene utama.");

        droppedBox = ActiveHologram;
        supplyReleased = true;
        releaseSequence++;
        instances.Remove("NEED_LOGISTICS");
        droppedBox.SendMessage("Release", SendMessageOptions.DontRequireReceiver);
    }

    private IEnumerator RemoveDroppedBoxAfterDelay(GameObject box, int sequence)
    {
        yield return new WaitForSeconds(releasedBoxHoldSeconds);
        if (box != null)
            Destroy(box);
        if (sequence == releaseSequence)
        {
            droppedBox = null;
            if (receivingZone != null)
                receivingZone.gameObject.SetActive(false);
        }
    }

    private static string Normalize(string label)
    {
        return string.IsNullOrWhiteSpace(label) ? string.Empty : label.Trim().ToUpperInvariant();
    }
}

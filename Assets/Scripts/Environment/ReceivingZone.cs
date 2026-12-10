using System;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ReceivingZone : MonoBehaviour
{
    [SerializeField] private string supplyTag = "SupplyBox";
    [SerializeField] private bool confirmOnCollision;
    public event Action<GameObject> OnSupplyApproaching;
    public event Action<GameObject> OnSupplyReceived;
    private bool approaching;
    private bool received;

    private void Reset() { GetComponent<Collider>().isTrigger = true; }

    private void OnTriggerEnter(Collider other)
    {
        if (confirmOnCollision)
            Approach(other.gameObject);
        else
            Receive(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (confirmOnCollision)
            Receive(collision.gameObject);
    }

    private void Receive(GameObject box)
    {
        if (received || !box.CompareTag(supplyTag)) return;
        received = true;
        Debug.Log("SUPPLY RECEIVED");
        OnSupplyReceived?.Invoke(box);
    }

    private void Approach(GameObject box)
    {
        if (approaching || received || !box.CompareTag(supplyTag)) return;
        approaching = true;
        OnSupplyApproaching?.Invoke(box);
    }

    public void ResetZone()
    {
        approaching = false;
        received = false;
    }
}

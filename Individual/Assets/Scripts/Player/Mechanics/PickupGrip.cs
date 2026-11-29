using UnityEngine;

/// <summary>Optional authored palm contact points, parented to a pickup object.
/// Each marker's forward axis points out of the contacted surface.</summary>
public sealed class PickupGrip : MonoBehaviour
{
    public Transform leftContact;
    public Transform rightContact;
}
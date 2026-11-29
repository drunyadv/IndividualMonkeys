using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace OopsAllMonkeys.Multiplayer
{
    // Scene-owned objects stay with the room. Only the current master simulates their physics.
    [RequireComponent(typeof(PhotonView), typeof(Rigidbody))]
    public sealed class NetworkPickup : MonoBehaviourPunCallbacks, IPunObservable
    {
        private static readonly HashSet<NetworkPickup> Items = new HashSet<NetworkPickup>();
        [SerializeField] private float pickupRange = 5f;
        [SerializeField] private float maxPickupMass = 50f;
        [SerializeField] private float followSpeed = 15f;
        [SerializeField] private float maxHoldSpeed = 20f;
        [SerializeField] private float breakDistance = 2.5f;
        [SerializeField] private float throwSpeed = 5f;
        [SerializeField] private float throwUpSpeed = 2f;
        private Rigidbody body;
        private int holderViewId;
        private Vector3 targetPosition;
        private Quaternion targetRotation;
        private Vector3 lastVelocity;
        private Vector3 lastAngularVelocity;
        private bool originalGravity;
        private float originalDamping;
        private float originalAngularDamping;
        private bool receivedSnapshot;
        private float missingHolderSince;
        public int HolderViewId => holderViewId;
        public bool HasAuthority => PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Items.Clear();

        public static NetworkPickup FindHeldBy(int playerViewId)
        {
            foreach (var item in Items) if (item != null && item.holderViewId == playerViewId) return item;
            return null;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            originalGravity = body.useGravity;
            originalDamping = body.linearDamping;
            originalAngularDamping = body.angularDamping;
            targetPosition = body.position;
            targetRotation = body.rotation;
        }

        public override void OnEnable() { base.OnEnable(); Items.Add(this); }
        public override void OnDisable() { Items.Remove(this); base.OnDisable(); }
        private void Start() => ConfigureAuthority();

        private void ConfigureAuthority()
        {
            body.isKinematic = !HasAuthority;
            body.collisionDetectionMode = HasAuthority ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            body.useGravity = holderViewId == 0 && originalGravity;
            body.linearDamping = holderViewId == 0 ? originalDamping : 0f;
            body.angularDamping = holderViewId == 0 ? originalAngularDamping : 10f;
            if (HasAuthority)
            {
                body.linearVelocity = lastVelocity;
                body.angularVelocity = lastAngularVelocity;
            }
        }

        public void RequestPickup(NetworkPlayer player)
        {
            if (player != null && player.IsLocal)
                photonView.RPC(nameof(PickupRequest), RpcTarget.MasterClient, player.photonView.ViewID);
        }

        [PunRPC]
        private void PickupRequest(int playerViewId, PhotonMessageInfo info)
        {
            if (!HasAuthority || holderViewId != 0 || body.mass > maxPickupMass) return;
            NetworkPlayer player = NetworkPlayer.Find(playerViewId);
            if (!Owns(player, info) || FindHeldBy(playerViewId) != null) return;
            Vector3 direction = body.worldCenterOfMass - player.AimOrigin;
            if (direction.sqrMagnitude > pickupRange * pickupRange || direction.sqrMagnitude < 0.001f) return;
            if (Vector3.Dot(player.AimRotation * Vector3.forward, direction.normalized) < 0.65f) return;
            // Line of sight uses the same collider selection as local pickup, excluding all avatars.
            int mask = ~(1 << LayerMask.NameToLayer("whatIsPlayer"));
            if (!Physics.Raycast(player.AimOrigin, direction.normalized, out var hit,
                    pickupRange, mask, QueryTriggerInteraction.Ignore) || hit.rigidbody != body) return;
            holderViewId = playerViewId;
            missingHolderSince = 0f;
            ConfigureAuthority();
        }

        public void RequestRelease(NetworkPlayer player, bool throwing)
        {
            if (player != null && player.IsLocal)
                photonView.RPC(nameof(ReleaseRequest), RpcTarget.MasterClient, player.photonView.ViewID, throwing);
        }

        [PunRPC]
        private void ReleaseRequest(int playerViewId, bool throwing, PhotonMessageInfo info)
        {
            var player = NetworkPlayer.Find(playerViewId);
            if (!HasAuthority || holderViewId != playerViewId || !Owns(player, info)) return;
            Vector3 velocity = throwing
                ? player.AimRotation * Vector3.forward * throwSpeed + Vector3.up * throwUpSpeed
                : Vector3.ClampMagnitude(body.linearVelocity, 3f);
            Release(velocity);
        }

        public void RequestRotation(NetworkPlayer player, Vector2 delta)
        {
            if (player != null && player.IsLocal)
                photonView.RPC(nameof(RotationRequest), RpcTarget.MasterClient, player.photonView.ViewID, delta);
        }

        [PunRPC]
        private void RotationRequest(int playerViewId, Vector2 delta, PhotonMessageInfo info)
        {
            var player = NetworkPlayer.Find(playerViewId);
            if (!HasAuthority || holderViewId != playerViewId || !Owns(player, info) ||
                float.IsNaN(delta.x) || float.IsNaN(delta.y) || float.IsInfinity(delta.x) || float.IsInfinity(delta.y)) return;
            delta = Vector2.ClampMagnitude(delta, 30f);
            body.MoveRotation(Quaternion.AngleAxis(delta.x, player.AimRotation * Vector3.up) *
                              Quaternion.AngleAxis(-delta.y, player.AimRotation * Vector3.right) * body.rotation);
        }

        private static bool Owns(NetworkPlayer player, PhotonMessageInfo info) =>
            player != null && info.Sender != null && player.photonView.OwnerActorNr == info.Sender.ActorNumber;

        private void Release(Vector3 velocity)
        {
            holderViewId = 0;
            lastVelocity = velocity;
            lastAngularVelocity = body.angularVelocity;
            ConfigureAuthority();
        }

        private void FixedUpdate()
        {
            if (!HasAuthority || holderViewId == 0) return;
            var holder = NetworkPlayer.Find(holderViewId);
            if (holder == null)
            {
                // A newly elected master may receive item state before the avatar's instantiate event.
                if (missingHolderSince == 0f) missingHolderSince = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - missingHolderSince > 1f) Release(Vector3.zero);
                return;
            }
            missingHolderSince = 0f;
            Vector3 difference = holder.HoldPosition - body.position;
            if (difference.sqrMagnitude > breakDistance * breakDistance) { Release(Vector3.zero); return; }
            body.linearVelocity = Vector3.ClampMagnitude(difference * followSpeed, maxHoldSpeed);
            body.angularVelocity = Vector3.zero;
        }

        private void Update()
        {
            if (HasAuthority || !receivedSnapshot) return;
            float blend = 1f - Mathf.Exp(-20f * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPosition, blend),
                Quaternion.Slerp(transform.rotation, targetRotation, blend));
        }

        public override void OnMasterClientSwitched(Player newMasterClient) => ConfigureAuthority();
        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            if (HasAuthority && holderViewId / PhotonNetwork.MAX_VIEW_IDS == otherPlayer.ActorNumber)
                Release(Vector3.ClampMagnitude(body.linearVelocity, 3f));
        }

        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            if (stream.IsWriting)
            {
                stream.SendNext(body.position);
                stream.SendNext(body.rotation);
                stream.SendNext(body.linearVelocity);
                stream.SendNext(body.angularVelocity);
                stream.SendNext(holderViewId);
            }
            else
            {
                Vector3 position = (Vector3)stream.ReceiveNext();
                Quaternion rotation = (Quaternion)stream.ReceiveNext();
                Vector3 velocity = (Vector3)stream.ReceiveNext();
                Vector3 angularVelocity = (Vector3)stream.ReceiveNext();
                int holder = (int)stream.ReceiveNext();
                // Old master packets can still arrive immediately after a switch.
                if (HasAuthority || info.Sender != PhotonNetwork.MasterClient) return;
                holderViewId = holder;
                lastVelocity = velocity;
                lastAngularVelocity = angularVelocity;
                float lag = Mathf.Clamp((float)(PhotonNetwork.Time - info.SentServerTime), 0f, 0.1f);
                targetPosition = position + velocity * lag;
                targetRotation = rotation;
                if (!receivedSnapshot) transform.SetPositionAndRotation(position, rotation);
                receivedSnapshot = true;
            }
        }
    }
}

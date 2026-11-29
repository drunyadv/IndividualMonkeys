using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace OopsAllMonkeys.Multiplayer
{
    [RequireComponent(typeof(PhotonView), typeof(Rigidbody))]
    public sealed class NetworkPlayer : MonoBehaviourPun, IPunObservable
    {
        public static NetworkPlayer Local { get; private set; }
        private static readonly Dictionary<int, NetworkPlayer> Players = new Dictionary<int, NetworkPlayer>();
        [SerializeField] private GameObject[] localObjects;
        [SerializeField] private Behaviour[] localBehaviours;
        [SerializeField] private Transform aim;
        [SerializeField] private Transform orientation;
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Vector3 holdOffset = new Vector3(0.65f, -0.1f, 1.6f);
        private Rigidbody body;
        private Vector3 targetPosition;
        private float yaw;
        private float pitch;
        private bool receivedSnapshot;
        public Vector3 AimOrigin => transform.position + Vector3.up * 0.5f;
        public Quaternion AimRotation => photonView.IsMine && aim != null ? aim.rotation : Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 HoldPosition => AimOrigin + AimRotation * holdOffset;
        public bool IsLocal => photonView.IsMine;
        public Rigidbody Body => body;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Local = null; Players.Clear(); }
        public static NetworkPlayer Find(int viewId) => Players.TryGetValue(viewId, out var player) ? player : null;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            bool local = photonView.IsMine;
            foreach (var component in localBehaviours) if (component != null) component.enabled = local;
            foreach (var localObject in localObjects) if (localObject != null) localObject.SetActive(local);
            body.isKinematic = !local;
            if (!local) body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            if (bodyRenderer != null)
            {
                bodyRenderer.shadowCastingMode = local ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                var properties = new MaterialPropertyBlock();
                Color color = Color.HSVToRGB((photonView.OwnerActorNr % 4) * 0.25f, 0.65f, 0.95f);
                properties.SetColor("_BaseColor", color);
                properties.SetColor("_Color", color);
                bodyRenderer.SetPropertyBlock(properties);
            }
            targetPosition = transform.position;
            if (local) Local = this;
            Players[photonView.ViewID] = this;
        }

        private void OnDestroy()
        {
            Players.Remove(photonView.ViewID);
            if (Local == this) Local = null;
        }

        private void Update()
        {
            if (photonView.IsMine || !receivedSnapshot) return;
            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            transform.position = Vector3.Distance(transform.position, targetPosition) > 5f
                ? targetPosition : Vector3.Lerp(transform.position, targetPosition, blend);
            if (orientation != null) orientation.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            if (stream.IsWriting)
            {
                Vector3 angles = aim != null ? aim.eulerAngles : transform.eulerAngles;
                stream.SendNext(body.position);
                stream.SendNext(body.linearVelocity);
                stream.SendNext(angles.y);
                stream.SendNext(Mathf.DeltaAngle(0f, angles.x));
            }
            else
            {
                Vector3 position = (Vector3)stream.ReceiveNext();
                Vector3 velocity = (Vector3)stream.ReceiveNext();
                yaw = (float)stream.ReceiveNext();
                pitch = (float)stream.ReceiveNext();
                float lag = Mathf.Clamp((float)(PhotonNetwork.Time - info.SentServerTime), 0f, 0.15f);
                targetPosition = position + velocity * lag;
                if (!receivedSnapshot) transform.position = targetPosition;
                receivedSnapshot = true;
            }
        }
    }
}

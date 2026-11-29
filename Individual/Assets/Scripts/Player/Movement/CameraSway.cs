using Unity.Cinemachine;
using UnityEngine;

public class CameraSway : MonoBehaviour
{
    [SerializeField] private CinemachineBasicMultiChannelPerlin noise;
    [SerializeField] private Rigidbody playerBody;
    [SerializeField] private float idleAmplitude = 0.2f;
    [SerializeField] private float walkAmplitude = 1.0f;
    [SerializeField] private float maxSpeed = 7f;
    [SerializeField] private float smoothing = 8f;

    private void LateUpdate()
    {
        Vector3 v = playerBody.linearVelocity; 
        v.y = 0f;
        float t = Mathf.Clamp01(v.magnitude / maxSpeed);
        float target = Mathf.Lerp(idleAmplitude, walkAmplitude, t);
        noise.AmplitudeGain = Mathf.Lerp(noise.AmplitudeGain, target, smoothing * Time.deltaTime);
    }
}
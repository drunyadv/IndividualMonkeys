using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Зеркало для URP. Вешается на Quad.
// Вторая камера снимает комнату "с обратной стороны" зеркала,
// а картинка выводится на материал с шейдером Custom/PlanarMirror.
[RequireComponent(typeof(Renderer))]
public class PlanarMirror : MonoBehaviour
{
    [Tooltip("Камера игрока. Если пусто, берётся камера с тегом MainCamera")]
    public Camera playerCamera;

    [Tooltip("Дополнительные слои отражения, например тело, скрытое от камеры первого лица.")]
    public LayerMask additionalReflectionLayers;

    [Range(0.25f, 1f)]
    [Tooltip("Качество отражения. Меньше значение = быстрее")]
    public float resolutionScale = 0.75f;

    public enum NormalAxis { Auto, Back, Forward, Up, Down, Right, Left }

    [Tooltip("Какая сторона объекта является зеркальной (куда смотрит отражение). Для Quad: Back. Для своей модели подберите по осям в режиме Local.")]
    public NormalAxis normalAxis = NormalAxis.Auto;

    [Tooltip("Небольшой отступ плоскости отсечения")]
    public float clipOffset = 0.01f;

    Camera mirrorCam;
    RenderTexture rt;
    Renderer rend;
    Material mat;

    static readonly int ReflectionTex = Shader.PropertyToID("_ReflectionTex");

    void Awake()
    {
        rend = GetComponent<Renderer>();
        mat = rend.material;

        var go = new GameObject("MirrorCamera_" + name);
        go.hideFlags = HideFlags.HideAndDontSave;
        mirrorCam = go.AddComponent<Camera>();
        mirrorCam.enabled = false;
        mirrorCam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
    }

    void LateUpdate()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return;

        // Размер текстуры отражения под размер экрана
        int w = Mathf.Max(16, Mathf.RoundToInt(playerCamera.pixelWidth * resolutionScale));
        int h = Mathf.Max(16, Mathf.RoundToInt(playerCamera.pixelHeight * resolutionScale));
        if (rt == null || rt.width != w || rt.height != h)
        {
            if (rt != null) { rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 24);
            rt.name = "MirrorRT";
            mat.SetTexture(ReflectionTex, rt);
        }

        // Не тратим ресурсы, если зеркало не видно
        if (!rend.isVisible) return;

        // Нормаль зеркала: выбранная ось объекта (в мировых координатах)
        Vector3 n = GetNormal(playerCamera.transform.position);

        // Плоскость зеркала: передняя поверхность объекта, а не его центр
        Bounds b = rend.bounds;
        float half = Mathf.Abs(n.x) * b.extents.x
                   + Mathf.Abs(n.y) * b.extents.y
                   + Mathf.Abs(n.z) * b.extents.z;
        Vector3 p = b.center + n * half;

        // Игрок должен быть перед зеркалом
        Transform pc = playerCamera.transform;
        if (Vector3.Dot(pc.position - p, n) <= 0f) return;

        // Камера отражения: копия камеры игрока, но "по ту сторону" зеркала
        mirrorCam.CopyFrom(playerCamera);
        mirrorCam.cullingMask |= additionalReflectionLayers.value;
        mirrorCam.targetTexture = null;
        mirrorCam.ResetProjectionMatrix();
        mirrorCam.aspect = playerCamera.aspect;

        mirrorCam.transform.position = ReflectPoint(pc.position, p, n);
        mirrorCam.transform.rotation = Quaternion.LookRotation(
            Vector3.Reflect(pc.forward, n),
            Vector3.Reflect(pc.up, n));

        // Отсекаем всё, что находится позади зеркала (например, стену)
        mirrorCam.projectionMatrix =
            mirrorCam.CalculateObliqueMatrix(CameraSpacePlane(mirrorCam, p, n));

        // Рендерим в текстуру (само зеркало на это время прячем)
        rend.enabled = false;
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(mirrorCam, request))
            RenderPipeline.SubmitRenderRequest(mirrorCam, request);
        rend.enabled = true;
    }

    Vector3 GetNormal(Vector3 viewerPos)
    {
        if (normalAxis == NormalAxis.Auto)
        {
            // Нормаль зеркала = самая тонкая сторона объекта, повёрнутая к игроку
            Vector3 axis = transform.up;
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Vector3 s = Vector3.Scale(mf.sharedMesh.bounds.size, transform.lossyScale);
                s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                if (s.x <= s.y && s.x <= s.z) axis = transform.right;
                else if (s.y <= s.z) axis = transform.up;
                else axis = transform.forward;
            }
            if (Vector3.Dot(viewerPos - rend.bounds.center, axis) < 0f) axis = -axis;
            return axis.normalized;
        }

        switch (normalAxis)
        {
            case NormalAxis.Forward: return transform.forward;
            case NormalAxis.Up:      return transform.up;
            case NormalAxis.Down:    return -transform.up;
            case NormalAxis.Right:   return transform.right;
            case NormalAxis.Left:    return -transform.right;
            default:                 return -transform.forward;
        }
    }

    static Vector3 ReflectPoint(Vector3 point, Vector3 planePoint, Vector3 normal)
    {
        return point - 2f * Vector3.Dot(point - planePoint, normal) * normal;
    }

    Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal)
    {
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cpos = m.MultiplyPoint(pos + normal * clipOffset);
        Vector3 cnormal = m.MultiplyVector(normal).normalized;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }

    void OnDestroy()
    {
        if (mirrorCam != null) Destroy(mirrorCam.gameObject);
        if (rt != null) { rt.Release(); Destroy(rt); }
    }
}

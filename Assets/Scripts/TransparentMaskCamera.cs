using UnityEngine;

[RequireComponent(typeof(Camera))]
public class TransparentMaskCamera : MonoBehaviour
{
    public Camera mainCamera;
    public Shader proximityShader;
    public float maxRange = 25f;

    private Camera _maskCam;

    void Awake()
    {
        _maskCam = GetComponent<Camera>();
        if (!mainCamera) mainCamera = Camera.main;
        Shader.SetGlobalFloat("_MaxRange", maxRange);
        if (proximityShader)
            _maskCam.SetReplacementShader(proximityShader, "RenderType");
    }

    void LateUpdate()
    {
        if (!mainCamera) return;
        transform.SetPositionAndRotation(mainCamera.transform.position, mainCamera.transform.rotation);
        _maskCam.fieldOfView = mainCamera.fieldOfView;
        _maskCam.nearClipPlane = mainCamera.nearClipPlane;
        _maskCam.farClipPlane = mainCamera.farClipPlane;
        Shader.SetGlobalFloat("_MaxRange", maxRange);
    }
}

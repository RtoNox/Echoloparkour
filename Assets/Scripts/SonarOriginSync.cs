using UnityEngine;

public class SonarOriginSync : MonoBehaviour
{
  public Transform playerFeet;
public Material sonarMaterial;
public float yOffset = 0.05f;

void LateUpdate()
{
    if (!playerFeet || !sonarMaterial) return;
    Vector3 origin = playerFeet.position + Vector3.up * yOffset;
    sonarMaterial.SetVector("_SonarWaveVector", new Vector4(origin.x, origin.y, origin.z, 0f));
}
}

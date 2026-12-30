using UnityEngine;

public class TurretVisualRig : MonoBehaviour
{
    [Header("Piezas separadas del modelo")]
    public Transform yawPivot;        // Giro horizontal
    public Transform pitchPivot;      // Opcional
    public Transform recoilPivot;     // Opcional

    [Header("Compensación inicial del modelo")]
    [Tooltip("Si el pivote viene tumbado -90° en X, pon aquí (0, 0, 0) o deja que Awake capture la inicial.")]
    public bool keepInitialYawOffset = true;
    public Vector3 extraYawEulerOffset = Vector3.zero;

    [Header("Velocidades")]
    public float turnSpeedDegPerSec = 360f;
    public float recoilDistance = 0.35f;
    public float recoilReturnSpeed = 4f;

    [Header("VFX / SFX al disparar")]
    public Transform vfxSpawnPoint;
    public ParticleSystem muzzleParticles;
    public GameObject fireVfxPrefab;
    public AudioSource audioSource;
    public AudioClip fireClip;

    private Quaternion yawInitialRot;
    private Quaternion yawOffsetRot = Quaternion.identity;
    private Vector3 recoilIdlePos;
    private float currentRecoil;

    private void Awake()
    {
        if (yawPivot != null)
        {
            yawInitialRot = yawPivot.localRotation;
            yawOffsetRot = keepInitialYawOffset
                ? yawPivot.localRotation * Quaternion.Euler(extraYawEulerOffset)
                : Quaternion.Euler(extraYawEulerOffset);
        }

        if (recoilPivot != null)
            recoilIdlePos = recoilPivot.localPosition;

        if (audioSource == null)
            audioSource = GetComponentInChildren<AudioSource>(true);

        AutoAssignPivotsByName();
    }

    [ContextMenu("Auto-Asignar Pivotes Por Nombre")]
    public void AutoAssignPivotsByName()
    {
        if (yawPivot == null) yawPivot = FindDeep(transform, "YawPivot");
        if (pitchPivot == null) pitchPivot = FindDeep(transform, "PitchPivot");
        if (recoilPivot == null) recoilPivot = FindDeep(transform, "RecoilPivot");
        if (vfxSpawnPoint == null) vfxSpawnPoint = FindDeep(transform, "FirePoint");
    }

    public void AimAt(Vector3 worldTargetPos, float deltaTime)
    {
        if (yawPivot == null) return;

        Vector3 flatDir = worldTargetPos - yawPivot.position;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude < 0.0001f) return;

        Quaternion lookRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
        Quaternion targetRot = lookRot * yawOffsetRot;

        yawPivot.rotation = Quaternion.RotateTowards(
            yawPivot.rotation,
            targetRot,
            turnSpeedDegPerSec * deltaTime
        );
    }

    public void ReturnToIdle(float deltaTime)
    {
        if (yawPivot == null) return;

        yawPivot.localRotation = Quaternion.RotateTowards(
            yawPivot.localRotation,
            yawInitialRot,
            turnSpeedDegPerSec * 0.5f * deltaTime
        );
    }

    public void PlayFireEffects()
    {
        currentRecoil = recoilDistance;

        if (muzzleParticles != null)
            muzzleParticles.Play();

        if (fireVfxPrefab != null)
        {
            Transform origin = GetFireOrigin();
            GameObject vfx = Instantiate(fireVfxPrefab, origin.position, origin.rotation);
            Destroy(vfx, 3f);
        }

        if (audioSource != null && fireClip != null)
            audioSource.PlayOneShot(fireClip);
    }

    public Transform GetFireOrigin()
    {
        if (vfxSpawnPoint != null) return vfxSpawnPoint;
        if (recoilPivot != null) return recoilPivot;
        if (pitchPivot != null) return pitchPivot;
        if (yawPivot != null) return yawPivot;
        return transform;
    }

    private void LateUpdate()
    {
        if (recoilPivot == null) return;

        currentRecoil = Mathf.MoveTowards(currentRecoil, 0f, recoilReturnSpeed * Time.deltaTime);
        recoilPivot.localPosition = recoilIdlePos - Vector3.forward * currentRecoil;
    }

    private static Transform FindDeep(Transform parent, string targetName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == targetName) return child;

            Transform nested = FindDeep(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }
}
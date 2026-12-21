using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    [Header("Velocidad y Suavizado de Movimiento")]
    public float moveSpeed = 30f;
    public float edgeScrollSensitivity = 20f;
    public float smoothTime = 0.15f;

    [Header("Configuración de Zoom Ortográfico")]
    public float orthoZoomSpeed = 12f;
    public float zoomSmoothTime = 0.12f;
    public float minOrthoSize = 6f;   // Zoom In máximo (más cerca)
    public float maxOrthoSize = 28f;  // Zoom Out máximo (más lejos)
    [Tooltip("Altura fija de seguridad en Y (no se usa para hacer zoom en ortográfica).")]
    public float fixedHeightY = 30f;

    [Header("Límites del Mapa (50x50 Grid)")]
    public float minX = -50f;
    public float maxX = 50f;
    public float minZ = -50f;
    public float maxZ = 50f;
    [Tooltip("Compensa los límites X/Z según el orthographicSize para evitar bordes vacíos en zoom out.")]
    public bool clampBoundsByOrthoSize = true;

    [Header("Opciones")]
    public bool enableEdgeScrolling = true;

    private Camera cam;
    private Vector3 targetPosition;
    private Vector3 currentVelocity;

    private float targetOrthoSize;
    private float orthoVelocity;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
    }

    private void Start()
    {
        targetPosition = transform.position;
        targetPosition.y = fixedHeightY;
        transform.position = targetPosition;

        targetOrthoSize = Mathf.Clamp(cam.orthographicSize, minOrthoSize, maxOrthoSize);
        cam.orthographicSize = targetOrthoSize;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;

        Vector2 inputDirection = Vector2.zero;

        // 1. Entrada por teclado
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) inputDirection.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) inputDirection.y -= 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) inputDirection.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) inputDirection.x += 1f;
        }

        // 2. Entrada por bordes de pantalla
        if (enableEdgeScrolling && mouse != null && Application.isFocused)
        {
            Vector2 mousePos = mouse.position.ReadValue();

            if (mousePos.x >= Screen.width - edgeScrollSensitivity) inputDirection.x += 1f;
            if (mousePos.x <= edgeScrollSensitivity) inputDirection.x -= 1f;
            if (mousePos.y >= Screen.height - edgeScrollSensitivity) inputDirection.y += 1f;
            if (mousePos.y <= edgeScrollSensitivity) inputDirection.y -= 1f;
        }

        if (inputDirection.sqrMagnitude > 1f)
        {
            inputDirection.Normalize();
        }

        // 3. Zoom ortográfico suave (In y Out)
        if (mouse != null)
        {
            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                // Normalizamos un poco el scroll para que ratones con pasos distintos respondan parejo
                float scrollStep = Mathf.Clamp(scrollY / 120f, -3f, 3f);
                targetOrthoSize -= scrollStep * orthoZoomSpeed;
                targetOrthoSize = Mathf.Clamp(targetOrthoSize, minOrthoSize, maxOrthoSize);
            }
        }

        float currentOrtho = Mathf.SmoothDamp(cam.orthographicSize, targetOrthoSize, ref orthoVelocity, zoomSmoothTime);
        cam.orthographicSize = currentOrtho;

        // 4. Movimiento relativo al plano XZ de la cámara (escala ligeramente con el zoom)
        Vector3 camForward = transform.forward;
        Vector3 camRight = transform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        float zoomFactor = Mathf.Lerp(0.65f, 1.35f, Mathf.InverseLerp(minOrthoSize, maxOrthoSize, currentOrtho));
        Vector3 desiredMove = (camForward * inputDirection.y) + (camRight * inputDirection.x);
        targetPosition += desiredMove * moveSpeed * zoomFactor * Time.deltaTime;

        // 5. Clamping de límites X / Z (con compensación opcional por zoom out)
        float effectiveMinX = minX;
        float effectiveMaxX = maxX;
        float effectiveMinZ = minZ;
        float effectiveMaxZ = maxZ;

        if (clampBoundsByOrthoSize)
        {
            float halfHeight = currentOrtho;
            float halfWidth = currentOrtho * cam.aspect;

            // Proyección aproximada del radio visible sobre XZ para cámara isométrica
            float padX = halfWidth * 0.5f;
            float padZ = halfHeight * 0.65f;

            effectiveMinX = minX + padX;
            effectiveMaxX = maxX - padX;
            effectiveMinZ = minZ + padZ;
            effectiveMaxZ = maxZ - padZ;

            // Si el mapa es más pequeño que el encuadre en zoom out máximo, centramos en vez de invertir min/max
            if (effectiveMinX > effectiveMaxX)
            {
                float centerX = (minX + maxX) * 0.5f;
                effectiveMinX = effectiveMaxX = centerX;
            }

            if (effectiveMinZ > effectiveMaxZ)
            {
                float centerZ = (minZ + maxZ) * 0.5f;
                effectiveMinZ = effectiveMaxZ = centerZ;
            }
        }

        targetPosition.x = Mathf.Clamp(targetPosition.x, effectiveMinX, effectiveMaxX);
        targetPosition.z = Mathf.Clamp(targetPosition.z, effectiveMinZ, effectiveMaxZ);
        targetPosition.y = fixedHeightY;

        // 6. Aplicar movimiento suavizado
        transform.position = Vector3.SmoothDamp(transform.position, targetPosition, ref currentVelocity, smoothTime);
    }
}
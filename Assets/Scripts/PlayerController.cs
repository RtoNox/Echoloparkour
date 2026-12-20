
using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 4.5f;
    public float sprintSpeed = 8f;
    public float crouchSpeed = 2.2f;
    public float acceleration = 12f;
    public float airControl = 0.25f;
    public float rotationSpeed = 15f;
    public float mouseSensitivity = 2f;

    [Header("Jump & Gravity")]
    public float jumpHeight = 1.4f;
    public float gravity = -20f;
    public float fallMultiplier = 2.2f;
    public float lowJumpMultiplier = 2.5f;
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.12f;

    [Header("Ledge Climb / Vault")]
    [Tooltip("How far in front of the player to search for a climbable surface.")]
    public float ledgeCheckForwardDistance = 1.2f;
    [Tooltip("Height above the feet for the WALL ray (mid-body).")]
    public float wallCheckHeight = 0.9f;
    [Tooltip("Height above the feet for the LEDGE ray (near top of player).")]
    public float ledgeCheckHeight = 1.6f;
    [Tooltip("Height above the wall hit to look for a top surface.")]
    public float ledgeCheckUpHeight = 2.4f;
    [Tooltip("How far above the ledge top the player is placed when climbing.")]
    public float climbHeightOffset = 0.1f;
    [Tooltip("Forward distance moved onto the ledge after climbing.")]
    public float climbForwardOffset = 0.7f;
    [Tooltip("Max height of a surface the player can climb.")]
    public float maxClimbHeight = 3.0f;
    [Tooltip("Minimum height (below this it's just a step).")]
    public float minClimbHeight = 0.2f;
    [Tooltip("Duration of the climb animation/lerp.")]
    public float climbDuration = 0.35f;
    public KeyCode climbKey = KeyCode.Space;

    [Header("Push Mechanic")]
    public float pushCooldown = 3f;
    public float pushRange = 1f;
    public float pushRadius = 0.6f;
    public float pushedPlayerDistance = 0.5f;
    public float pusherRecoilDistance = 0.25f;
    [Tooltip("How quickly push knockback and recoil decelerate. Higher = snappier, lower = longer slide.")]
    public float externalForceDamping = 14f;
    public LayerMask playerLayerMask = ~0;
    private float nextPushTime = 3f;
    private Vector3 externalVel;

    [Header("Ground Check (Raycast)")]
    public Transform groundCheckPoint;
    public float groundCheckDistance = 0.2f;
    public float groundCheckRadius = 0.28f;
    public bool debugGroundRay = true;
    public bool debugClimbRays = true;
    private bool justLanded;
    private bool isGrounded;
    private bool wasGrounded;
    private GameObject groundObject;
    private float lastGroundedTime;
    private float lastJumpPressedTime;

    [Header("References")]
    public Camera playerCamera;

    [Header("Script Buttons")]
    [Tooltip("Each entry: pick a key + drag in a script. When the key is pressed, that script runs.")]
    public List<ScriptButton> buttons = new List<ScriptButton>();

    private CharacterController controller;
    private Vector3 velocity;
    private Vector3 currentHorizontalVel;
    private float xRotation = 0f;

    private bool isClimbing = false;
    private Vector3 climbStartPos;
    private Vector3 climbTargetPos;
    private float climbTimer = 0f;

    [Header("Echolocation settings")]
    public GameObject Terrainscanner;
    public GameObject Terrainscanner2;
    public float duration = 10;
    public float size = 500;
    public float cooldown = 3f;
    private float nextScan = 0f;

    [Header("SFX")]
    [SerializeField] private AudioClip sonarSFX;
    [SerializeField] private AudioClip[] footstepSFXs;
    [SerializeField] private AudioClip[] FallingSFXs;
    [SerializeField] private float footstepInterval = 0.5f;
    private float footstepTimer;
    [SerializeField] private float highFallThreshold = 10f;
    [SerializeField] private float lowFallThreshold = 3f;
    private float airStartHeight;
    private Coroutine fallingCoroutine;
    private AudioSource fallLoopSource;
    [SerializeField] private AudioClip softLandingSFX;
    [SerializeField] private AudioClip hardLandingSFX;
    [SerializeField] private AudioClip pushHitSFX;
    [SerializeField] private AudioClip pushMissSFX;

    private AudioSource source;

    [Serializable]
    public class ScriptButton
    {
        public string label = "New Button";
        public KeyCode key = KeyCode.E;
        public MonoBehaviour targetScript;
        public bool onKeyDownOnly = true;
    }

    public interface IScriptTrigger
    {
        void Trigger();
    }

    void Start()
    {
        source = GetComponent<AudioSource>();
        controller = GetComponent<CharacterController>();

        if (SceneManager.GetActiveScene().name == "Lobby")
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>();
    }

    void Update()
    {
        if (!IsOwner)
            return;

        if (SceneManager.GetActiveScene().name != "SampleScene")
            return;

        // Stop all gameplay input while pause menu is open.
        if (MenuManager.IsPaused)
            return;

        // Lock cursor only when the pause menu is closed.
        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Input.GetKeyDown(KeyCode.E) && Time.time >= nextScan)
        {
            SpawnScanner();
            nextScan = Time.time + cooldown;

            if (CooldownUI.instance != null)
                CooldownUI.instance.TriggerEcholocationCooldown();
        }

        HandleMouseLook();

        if (isClimbing)
        {
            UpdateClimb();
            HandleScriptButtons();
            return;
        }

        HandlePushInput();
        CheckGrounded();
        HandleFallingSFX();
        HandleExternalVelocity();
        HandleMovement();

        bool climbStarted = TryStartClimb();

        if (!climbStarted)
            HandleJumpAndGravity();

        HandleScriptButtons();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsOwner)
            enabled = false;
    }

    void HandlePushInput()
    {
        if (!Input.GetMouseButtonDown(0))
            return;

        if (Time.time < nextPushTime)
            return;

        nextPushTime = Time.time + pushCooldown;

        if (CooldownUI.instance != null)
            CooldownUI.instance.TriggerPushCooldown();

        Vector3 pushOrigin = playerCamera != null
            ? playerCamera.transform.position
            : transform.position + Vector3.up * (controller.height * 0.5f);

        Vector3 pushDir = playerCamera != null
            ? playerCamera.transform.forward
            : transform.forward;

        Vector3 horizontalPushDir = new Vector3(pushDir.x, 0f, pushDir.z);
        if (horizontalPushDir.sqrMagnitude < 0.0001f)
            horizontalPushDir = transform.forward;
        horizontalPushDir.Normalize();

        RaycastHit[] hits = Physics.SphereCastAll(
            pushOrigin,
            pushRadius,
            pushDir,
            pushRange,
            playerLayerMask,
            QueryTriggerInteraction.Ignore
        );

        PlayerController targetPlayer = null;
        float closestDistance = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.root == transform.root)
                continue;

            PlayerController candidate = hit.collider.GetComponentInParent<PlayerController>();
            if (candidate != null && candidate != this && hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                targetPlayer = candidate;
            }
        }

        if (targetPlayer != null)
        {
            RequestPushPlayerServerRpc(targetPlayer.NetworkObjectId, horizontalPushDir, pushedPlayerDistance);
            ApplySmoothDisplacement(-horizontalPushDir * pusherRecoilDistance);

            if (pushHitSFX != null)
                SoundManager.instance.PlaySFX(pushHitSFX, transform, 1f);
        }
        else
        {
            if (pushMissSFX != null)
                SoundManager.instance.PlaySFX(pushMissSFX, transform, 1f);
        }
    }

    void HandleExternalVelocity()
    {
        if (externalVel.sqrMagnitude < 0.0001f)
        {
            externalVel = Vector3.zero;
            return;
        }

        ApplyDisplacement(externalVel * Time.deltaTime);
        externalVel *= Mathf.Exp(-externalForceDamping * Time.deltaTime);
    }

    [ServerRpc]
    void RequestPushPlayerServerRpc(ulong targetNetworkObjectId, Vector3 direction, float distance)
    {
        if (!NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(targetNetworkObjectId, out NetworkObject targetNetObj))
            return;

        PlayerController targetController = targetNetObj.GetComponent<PlayerController>();
        if (targetController == null)
            return;

        targetController.ReceivePushClientRpc(direction.normalized, distance);
    }

    [ClientRpc]
    public void ReceivePushClientRpc(Vector3 direction, float distance)
    {
        if (!IsOwner)
            return;

        ApplySmoothDisplacement(direction * distance);
    }

    public void ApplySmoothDisplacement(Vector3 displacement)
    {
        externalVel += displacement * externalForceDamping;
    }

    public void ApplyDisplacement(Vector3 displacement)
    {
        if (controller != null && controller.enabled)
        {
            controller.Move(displacement);
        }
        else
        {
            transform.position += displacement;
        }
    }

    void HandleMouseLook()
    {
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        playerCamera.transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        transform.Rotate(Vector3.up * mouseX);
    }

    void CheckGrounded()
    {
        bool previousGrounded = isGrounded;

        Vector3 origin = groundCheckPoint != null ? groundCheckPoint.position : transform.position;
        float dist = groundCheckDistance + 0.1f;

        isGrounded = false;
        groundObject = null;

        RaycastHit[] hits = Physics.SphereCastAll(
            origin,
            groundCheckRadius,
            Vector3.down,
            dist,
            ~0,
            QueryTriggerInteraction.Ignore
        );

        foreach (var hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            isGrounded = true;
            groundObject = hit.collider.gameObject;
            break;
        }

        justLanded = !previousGrounded && isGrounded;

        if (previousGrounded && !isGrounded)
        {
            airStartHeight = transform.position.y;
            Debug.Log($"Started fall at {airStartHeight}");
        }

        if (isGrounded)
            lastGroundedTime = Time.time;
    }

    private IEnumerator PlayHighFallSequence()
    {
        SoundManager.instance.PlaySFX(
            FallingSFXs[0],
            transform,
            1f
        );

        yield return new WaitForSeconds(FallingSFXs[0].length);

        if (isGrounded)
        {
            fallingCoroutine = null;
            yield break;
        }

        fallLoopSource = SoundManager.instance.PlayLoopingSFX(
            FallingSFXs[1],
            transform,
            1f
        );

        fallingCoroutine = null;
    }

    void HandleFallingSFX()
    {
        float fallDistance = airStartHeight - transform.position.y;

        if (!isGrounded)
        {
            if (fallDistance >= highFallThreshold &&
                fallingCoroutine == null &&
                fallLoopSource == null)
            {
                Debug.Log("Starting high fall sequence");

                fallingCoroutine = StartCoroutine(
                    PlayHighFallSequence()
                );
            }
            else if (fallDistance >= lowFallThreshold &&
                     fallLoopSource == null &&
                     fallingCoroutine == null)
            {
                Debug.Log("Starting low fall loop");

                fallLoopSource = SoundManager.instance.PlayLoopingSFX(
                    FallingSFXs[1],
                    transform,
                    1f
                );
            }
        }
        else
        {
            // Just landed
            if (justLanded)
            {
                if (fallDistance >= highFallThreshold)
                {
                    SoundManager.instance.PlaySFX(
                        hardLandingSFX,
                        transform,
                        1f
                    );
                }
                else if (fallDistance >= lowFallThreshold)
                {
                    SoundManager.instance.PlaySFX(
                        softLandingSFX,
                        transform,
                        1f
                    );
                }
            }

            if (fallingCoroutine != null)
            {
                StopCoroutine(fallingCoroutine);
                fallingCoroutine = null;
            }

            if (fallLoopSource != null)
            {
                fallLoopSource.Stop();
                Destroy(fallLoopSource.gameObject);
                fallLoopSource = null;
            }
        }
    }

    void HandleMovement()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");

        Vector3 inputDir = (transform.right * x + transform.forward * z);
        if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();

        float targetSpeed = walkSpeed;
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            targetSpeed = sprintSpeed;

        Vector3 targetVel = inputDir * targetSpeed;

        float accel = isGrounded ? acceleration : acceleration * airControl;
        currentHorizontalVel = Vector3.Lerp(
            currentHorizontalVel,
            targetVel,
            accel * Time.deltaTime
        );

        controller.Move(currentHorizontalVel * Time.deltaTime);

        if (isGrounded && inputDir.magnitude > 0.1f)
        {
            footstepTimer -= Time.deltaTime;

            if (footstepTimer <= 0f)
            {
                SoundManager.instance.PlayRandomSFX(
                    footstepSFXs,
                    transform,
                    0.5f
                );

                footstepTimer = Input.GetKey(KeyCode.LeftShift)
                    ? 0.3f
                    : 0.5f;
            }
        }
        else
        {
            footstepTimer = 0f;
        }
    }

    void HandleJumpAndGravity()
    {
        if (Input.GetButtonDown("Jump"))
            lastJumpPressedTime = Time.time;

        bool canJump = (Time.time - lastGroundedTime) <= coyoteTime;
        bool wantsJump = (Time.time - lastJumpPressedTime) <= jumpBufferTime;

        if (isGrounded && velocity.y < 0f)
            velocity.y = -2f;

        if (canJump && wantsJump)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            lastJumpPressedTime = -999f;
            lastGroundedTime = -999f;
        }

        float g = gravity;
        if (velocity.y < 0f)
            g *= fallMultiplier;
        else if (velocity.y > 0f && !Input.GetButton("Jump"))
            g *= lowJumpMultiplier;

        velocity.y += g * Time.deltaTime;
        velocity.y = Mathf.Max(velocity.y, -50f);

        controller.Move(new Vector3(0f, velocity.y, 0f) * Time.deltaTime);
    }

    bool TryStartClimb()
    {
        if (!Input.GetKeyDown(climbKey)) return false;

        Vector3 forward = transform.forward;
        float halfHeight = controller.height * 0.5f;
        Vector3 feetPos = transform.position - Vector3.up * halfHeight;

        const int VERTICAL_SAMPLES = 7;
        const int HORIZONTAL_SAMPLES = 5;

        float halfWidth = Mathf.Max(controller.radius, 0.3f);
        float chestY = feetPos.y + halfHeight;

        RaycastHit bestHit = default;
        bool foundSurface = false;
        float bestScore = float.MaxValue;

        for (int v = 0; v < VERTICAL_SAMPLES; v++)
        {
            float t = v / (float)(VERTICAL_SAMPLES - 1);
            float sampleY = Mathf.Lerp(
                feetPos.y + 0.15f,
                feetPos.y + controller.height + 0.15f,
                t
            );

            for (int h = 0; h < HORIZONTAL_SAMPLES; h++)
            {
                float u = (HORIZONTAL_SAMPLES == 1)
                    ? 0f
                    : (h / (float)(HORIZONTAL_SAMPLES - 1)) * 2f - 1f;

                Vector3 lateral = transform.right * (u * halfWidth);
                Vector3 origin = new Vector3(
                    transform.position.x + lateral.x,
                    sampleY,
                    transform.position.z + lateral.z
                );

                if (debugClimbRays)
                    Debug.DrawRay(origin, forward * ledgeCheckForwardDistance, Color.yellow, 0.35f);

                if (Physics.Raycast(origin, forward, out RaycastHit h2,
                        ledgeCheckForwardDistance, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h2.collider.transform.IsChildOf(transform)) continue;

                    float score = Mathf.Abs(sampleY - chestY);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestHit = h2;
                        foundSurface = true;
                    }
                }
            }
        }

        if (!foundSurface)
        {
            if (!TryDetectShortLedge(feetPos, forward, out bestHit))
                return false;
        }

        Vector3 topOriginBase = bestHit.point + Vector3.up * ledgeCheckUpHeight;
        float downDistance = ledgeCheckUpHeight + 1.0f;

        RaycastHit topHit = default;
        bool foundTop = false;

        float[] forwardOffsets = { -0.15f, 0f, 0.15f, 0.35f, 0.6f };
        foreach (float off in forwardOffsets)
        {
            Vector3 origin = topOriginBase + forward * off;

            if (debugClimbRays)
                Debug.DrawRay(origin, Vector3.down * downDistance, Color.cyan, 0.35f);

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit th,
                    downDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (th.collider.transform.IsChildOf(transform)) continue;

                if (th.point.y <= bestHit.point.y + 0.02f) continue;

                if (Vector3.Angle(th.normal, Vector3.up) > 60f) continue;

                topHit = th;
                foundTop = true;
                break;
            }
        }

        if (!foundTop) return false;

        float ledgeHeight = topHit.point.y - feetPos.y;
        if (ledgeHeight < minClimbHeight || ledgeHeight > maxClimbHeight) return false;

        Vector3 landingFeetPos = topHit.point + forward * climbForwardOffset;
        Vector3 landingCenter = landingFeetPos + Vector3.up * (halfHeight + climbHeightOffset);

        if (!HasClearance(landingCenter))
        {
            bool ok = false;
            for (float extra = 0.3f; extra <= 1.0f; extra += 0.35f)
            {
                Vector3 tryCenter = topHit.point
                                    + forward * (climbForwardOffset + extra)
                                    + Vector3.up * (halfHeight + climbHeightOffset);

                if (HasClearance(tryCenter))
                {
                    landingCenter = tryCenter;
                    ok = true;
                    break;
                }
            }

            if (!ok)
            {
                if (debugClimbRays)
                    Debug.Log("[Climb] Landing area blocked.");
                return false;
            }
        }

        isClimbing = true;
        climbTimer = 0f;
        climbStartPos = transform.position;
        climbTargetPos = landingCenter;
        velocity = Vector3.zero;
        currentHorizontalVel = Vector3.zero;
        externalVel = Vector3.zero;
        controller.enabled = false;

        if (debugClimbRays)
        {
            Debug.Log($"[PlayerController] Climbing '{topHit.collider.name}'. " +
                      $"Height = {ledgeHeight:F2}m");
            Debug.DrawLine(climbStartPos, climbTargetPos, Color.green, 1f);
        }

        return true;
    }

    bool HasClearance(Vector3 center)
    {
        float radius = controller.radius * 0.95f;
        float cylHeight = Mathf.Max(0f, controller.height - radius * 2f);

        Vector3 p1 = center + Vector3.up * (cylHeight * 0.5f);
        Vector3 p2 = center - Vector3.up * (cylHeight * 0.5f);

        bool wasEnabled = controller.enabled;
        controller.enabled = false;

        bool blocked = Physics.CheckCapsule(
            p1, p2, radius, ~0, QueryTriggerInteraction.Ignore);

        controller.enabled = wasEnabled;
        return !blocked;
    }

    bool TryDetectShortLedge(Vector3 feetPos, Vector3 forward, out RaycastHit hit)
    {
        Vector3 origin = feetPos + Vector3.up * (controller.height * 0.15f);
        Vector3 dir = (forward + Vector3.down * 0.25f).normalized;

        if (Physics.Raycast(origin, dir, out hit,
                ledgeCheckForwardDistance * 1.2f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform)) return false;
            return true;
        }

        hit = default;
        return false;
    }

    void UpdateClimb()
    {
        climbTimer += Time.deltaTime;
        float t = Mathf.Clamp01(climbTimer / climbDuration);

        float eased = t * t * (3f - 2f * t);

        Vector3 pos = Vector3.Lerp(climbStartPos, climbTargetPos, eased);
        pos.y += Mathf.Sin(eased * Mathf.PI) * 0.15f;

        transform.position = pos;

        if (t >= 1f)
        {
            isClimbing = false;
            controller.enabled = true;
            velocity.y = 0f;
        }
    }

    void HandleScriptButtons()
    {
        foreach (var btn in buttons)
        {
            if (btn.targetScript == null) continue;

            bool shouldFire = btn.onKeyDownOnly
                ? Input.GetKeyDown(btn.key)
                : Input.GetKey(btn.key);

            if (!shouldFire) continue;

            if (btn.targetScript is IScriptTrigger trigger)
            {
                trigger.Trigger();
            }
            else
            {
                Debug.LogWarning(
                    $"[PlayerController] '{btn.targetScript.name}' does not implement IScriptTrigger.");
            }
        }
    }

    void SpawnScanner()
    {
        GameObject terrainScanner = Instantiate(Terrainscanner, gameObject.transform.position, Quaternion.identity) as GameObject;
        SoundManager.instance.PlaySFX(sonarSFX, transform, 1f);
        Destroy(terrainScanner, duration + 1);
   
    }
}

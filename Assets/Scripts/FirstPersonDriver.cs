using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(PlayerInput))]
public sealed class FirstPersonDriver : MonoBehaviour
{
    [SerializeField] private Transform eye;
    [SerializeField] private Transform doorApproach;
    [SerializeField] private Transform driverSeat;
    [SerializeField] private Renderer capsuleBody;
    [SerializeField, Min(0f)] private float walkSpeed = 3f;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Min(0f)] private float stickLookSpeed = 150f;
    [SerializeField, Min(0f)] private float seatViewTurnSpeed = 180f;
    [SerializeField, Min(0f)] private float entryDistance = 1.35f;

    private CharacterController character;
    private InputAction move;
    private InputAction look;
    private InputAction interact;
    private Transform seatFocus;
    private float pitch;
    private float seatYaw;
    private float verticalSpeed;

    public bool IsSeated { get; private set; }
    public bool CanEnter => !IsSeated &&
        (transform.position - doorApproach.position).sqrMagnitude <= entryDistance * entryDistance;
    public bool InteractPressed => interact.WasPressedThisFrame();

    private void Start()
    {
        character = GetComponent<CharacterController>();
        InputActionAsset actions = GetComponent<PlayerInput>().actions;
        move = actions.FindAction("Player/Move", true);
        look = actions.FindAction("Player/Look", true);
        interact = actions.FindAction("Player/Interact", true);
    }

    private void Update()
    {
        UpdateCursor();

        if (IsSeated)
        {
            UpdateSeatView();
            return;
        }

        Walk();
        if (CanEnter && InteractPressed)
            EnterVehicle();
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
    }

    public void LookAtExamTarget(Transform target)
    {
        seatFocus = target;
    }

    private void Walk()
    {
        Vector2 lookDelta = ReadLookDelta();
        transform.Rotate(0f, lookDelta.x, 0f);
        pitch = Mathf.Clamp(pitch - lookDelta.y, -80f, 80f);
        eye.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        Vector2 moveInput = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        Vector3 velocity = (transform.right * moveInput.x + transform.forward * moveInput.y) * walkSpeed;
        verticalSpeed = character.isGrounded ? -2f : verticalSpeed + Physics.gravity.y * Time.deltaTime;
        velocity.y = verticalSpeed;
        character.Move(velocity * Time.deltaTime);
    }

    private Vector2 ReadLookDelta()
    {
        bool isMouse = look.activeControl?.device is Pointer;
        if (isMouse && Cursor.lockState != CursorLockMode.Locked)
            return Vector2.zero;

        float sensitivity = isMouse ? mouseSensitivity : stickLookSpeed * Time.deltaTime;
        return look.ReadValue<Vector2>() * sensitivity;
    }

    private void EnterVehicle()
    {
        // 플레이어를 좌석에 고정하고 카메라를 운전자의 눈 위치로 옮긴다.
        character.enabled = false;
        capsuleBody.enabled = false;
        transform.SetParent(driverSeat, false);
        transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        eye.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        pitch = 0f;
        IsSeated = true;
    }

    private void UpdateSeatView()
    {
        if (seatFocus == null)
        {
            Vector2 delta = ReadLookDelta();
            seatYaw = Mathf.Clamp(seatYaw + delta.x, -95f, 95f);
            pitch = Mathf.Clamp(pitch - delta.y, -65f, 65f);
            eye.localRotation = Quaternion.Euler(pitch, seatYaw, 0f);
            return;
        }

        Vector3 direction = seatFocus.position - eye.position;
        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion destination = Quaternion.LookRotation(direction, driverSeat.up);
            eye.rotation = Quaternion.RotateTowards(eye.rotation, destination, seatViewTurnSpeed * Time.deltaTime);
        }
    }

    private static void UpdateCursor()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            Cursor.lockState = CursorLockMode.None;
        else if (Mouse.current?.leftButton.wasPressedThisFrame == true)
            Cursor.lockState = CursorLockMode.Locked;
    }
}

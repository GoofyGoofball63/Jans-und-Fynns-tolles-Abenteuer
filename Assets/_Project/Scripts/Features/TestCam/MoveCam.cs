using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;

public class MoveCam : MonoBehaviour
{
    private CharacterController controller;
    private Transform cam;
    [SerializeField] private float speed = 1f;
    private SlimeMove carried;
    [SerializeField] private SlimeSpawner spawner;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        cam = Camera.main.transform;
    }

    private void Update()
    {
        Vector3 direction = new Vector3();

        if (Keyboard.current.wKey.isPressed) direction += Vector3.forward;
        if (Keyboard.current.aKey.isPressed) direction += Vector3.left;
        if (Keyboard.current.sKey.isPressed) direction += Vector3.back;
        if (Keyboard.current.dKey.isPressed) direction += Vector3.right;

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (carried != null)
            {
                carried.PickUp();
                carried = null;
            }
            else if (Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 4f) && hit.collider.TryGetComponent(out SlimeMove slime))
            {
                slime.PickUp();
                carried = slime;
            }
        }

        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            spawner.SpawnSlime();
        }

        Vector3 move = cam.forward * direction.z + cam.right * direction.x;
        move.y = 0f;
        controller.SimpleMove(move.normalized * speed);
    }
}
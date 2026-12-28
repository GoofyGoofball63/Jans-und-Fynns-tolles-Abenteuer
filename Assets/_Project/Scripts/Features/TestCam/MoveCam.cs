using UnityEngine;
using UnityEngine.InputSystem;

public class MoveCam : MonoBehaviour
{
    [SerializeField] private float speed = 1f;

    private void Update()
    {
        Vector3 direction = new Vector3();

        if (Keyboard.current.wKey.isPressed) direction += Vector3.forward;
        if (Keyboard.current.aKey.isPressed) direction += Vector3.left;
        if (Keyboard.current.sKey.isPressed) direction += Vector3.back;
        if (Keyboard.current.dKey.isPressed) direction += Vector3.right;

        transform.position += direction.normalized * speed * Time.deltaTime;
    }
}
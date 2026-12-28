using UnityEngine;
using UnityEngine.InputSystem;

public class SlimeJiggle : MonoBehaviour
{
    [SerializeField] private float stiffness = 150f;
    [SerializeField] private float damping = 6f;

    private float offset;
    private float velocity;

    private void Update()
    {
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            velocity = -3f;
        }

        velocity += (-stiffness * offset - damping * velocity) * Time.deltaTime;
        offset += velocity * Time.deltaTime;

        transform.localScale = new Vector3(1 - offset * 0.5f, 1 + offset, 1 - offset * 0.5f);
    }

    public void Jiggle(float strenght)
    {
        velocity = -strenght;
    }
}
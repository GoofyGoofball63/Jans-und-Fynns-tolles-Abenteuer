using UnityEngine;

public class SlimeMove : MonoBehaviour
{
    private Collider col;
    private Rigidbody rb;
    [SerializeField] private float speed = 4f;
    [SerializeField] private float pickUpRange = 3f;
    private Vector3 direction = new Vector3();
    private int count = 0;
    private SlimeJiggle jiggle;
    private bool IsPickedUp = false;
    private Transform cam;
    [SerializeField] private float throwForce = 5f;
    private float throwTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        cam = Camera.main.transform;
        jiggle = GetComponent<SlimeJiggle>();
        NewDirection();
        col = GetComponent<Collider>();
    }
    private void FixedUpdate()
    {
        if (throwTimer > 0f)
        {
            throwTimer -= Time.deltaTime;
            return;
        }

        if (IsPickedUp == false)
        {
            count++;

            if (count >= 100)
            {
                NewDirection();
                count = 0;
            }

            rb.linearVelocity = new Vector3(direction.x * speed, rb.linearVelocity.y, direction.z * speed);
        }
    }

    private void LateUpdate()
    {
        if (IsPickedUp)
        {
            transform.position = cam.position + cam.forward;
        }
    }

    private void NewDirection()
    {
        direction = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
        jiggle.Jiggle(2f);
    }

    public void PickUp()
    {
        float distance = Vector3.Distance(cam.position, transform.position);
        if (distance > pickUpRange) return;

        if (IsPickedUp == false)
        {
            rb.isKinematic = true;
            col.enabled = false;
            transform.position += Vector3.up * 0.5f;
            jiggle.Jiggle(3f);
            IsPickedUp = true;
        }
        else
        {
            rb.isKinematic = false;
            col.enabled = true;
            rb.linearVelocity = cam.forward * throwForce + Vector3.up * 2f;
            throwTimer = 1f;
            jiggle.Jiggle(3f);
            IsPickedUp = false;
        }
    }
}
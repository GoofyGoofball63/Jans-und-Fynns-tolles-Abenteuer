using UnityEngine;

public class SlimeMove : MonoBehaviour
{
    [SerializeField] private float speed = 2f;
    private Vector3 direction = new Vector3();
    private int count = 0;
    private SlimeJiggle jiggle;

    private void Awake()
    {
        jiggle = GetComponent<SlimeJiggle>();
        NewDirection();
    }
    private void FixedUpdate()
    {
        count++;

        if (count >= 100)
        {
            NewDirection();
            count = 0;
        }

        transform.position += direction.normalized * speed * Time.deltaTime;
    }

    private void NewDirection()
    {
        direction = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
        jiggle.Jiggle(2f);
    }
}
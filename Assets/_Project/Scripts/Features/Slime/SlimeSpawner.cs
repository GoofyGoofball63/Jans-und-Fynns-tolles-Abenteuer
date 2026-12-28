using UnityEngine;
using UnityEngine.InputSystem;

public class SlimeSpawner : MonoBehaviour
{
    [SerializeField] private GameObject slimePrefab;
    [SerializeField] private int amount = 10;

    private void Start()
    {
        for (int i = 0; i < amount; i++)
        {
            SpawnSlime();
        }
    }

    public void SpawnSlime()
    {
        Vector3 position = new Vector3(Random.Range(-4f, 4f), 1f, Random.Range(-4f, 4f));
        Instantiate(slimePrefab, position, Quaternion.identity);
    }
}
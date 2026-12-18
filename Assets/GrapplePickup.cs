using UnityEngine;

[RequireComponent(typeof(Collider))]
public class GrapplePickup : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float rotationSpeed = 90f;
    [SerializeField] private float bobAmplitude = 0.25f;
    [SerializeField] private float bobFrequency = 2f;

    private Vector3 startPos;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
        startPos = transform.position;
    }

    private void Update()
    {
        transform.Rotate(Vector3.up * rotationSpeed * Time.deltaTime, Space.World);
        float newY = startPos.y + Mathf.Sin(Time.time * bobFrequency) * bobAmplitude;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            // Now we ask for the ToolManager instead of the GrapplingGun
            ToolManager manager = other.GetComponentInChildren<ToolManager>();

            if (manager != null)
            {
                manager.UnlockGrapple();
                Destroy(gameObject);
            }
        }
    }
}
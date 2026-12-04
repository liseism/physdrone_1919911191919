using UnityEngine;

public class propellerRotation : MonoBehaviour
{
    GameObject dronePropeller;
    float rotationSpeed = 1000f; // degrees per second
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        dronePropeller = GetComponent<GameObject>();
    }

    // Update is called once per frame
    void Update()
    {
        // Rotate the propeller around its local Y-axis
        transform.Rotate(Vector3.back, rotationSpeed * Time.deltaTime);
    }
}

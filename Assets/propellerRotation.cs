using UnityEngine;

public class propellerRotation : MonoBehaviour
{
    GameObject dronePropeller;
    float rotationSpeed = 1000f; // degrees per second
    void Start()
    {
        dronePropeller = GetComponent<GameObject>();
    }

    void Update()
    {
        //back is y for some reason
        transform.Rotate(Vector3.back, rotationSpeed * Time.deltaTime);
    }
}

using UnityEngine;
using System.Collections.Generic;

public class Whirlwind : MonoBehaviour
{
    [Header("Droplet Settings")]
    public GameObject dropletPrefab; 
    public float spawnRate = 50f;    
    public float dropletLifetime = 3.0f;
    public float startSpeed = 5.0f;  
    public float coneAngle = 15.0f;  

    [Header("Force Settings (Mass = 1kg)")]
    public float liftForce = 12.0f; 
    public float windForceBase = 1.0f;
    public float windForcePerHeight = 1.5f;
    public float inwardForce = 10.0f;

    private class Droplet
    {
        public Rigidbody rb;
        public float deathTime;
    }
    
    private List<Droplet> activeDroplets = new List<Droplet>();
    private List<GameObject> pooledDroplets = new List<GameObject>();
    private float spawnTimer = 0f;

 void Update()
    {
        spawnTimer += Time.deltaTime;
        float timeBetweenSpawns = 1f / spawnRate;

        while (spawnTimer >= timeBetweenSpawns)
        {
            SpawnDroplet();
            spawnTimer -= timeBetweenSpawns;
        }
        for (int i = activeDroplets.Count - 1; i >= 0; i--)
        {
            if (Time.time >= activeDroplets[i].deathTime)
            {
                GameObject dropObj = activeDroplets[i].rb.gameObject;
                dropObj.SetActive(false);
                pooledDroplets.Add(dropObj);
                
                activeDroplets.RemoveAt(i);
            }
        }
    }

    void FixedUpdate()
    {
        foreach (Droplet drop in activeDroplets)
        {
            if (drop.rb == null || !drop.rb.gameObject.activeInHierarchy) continue;

            Vector3 pos = drop.rb.position;
            Vector3 relativePos = pos - transform.position;
            
            Vector3 flatPos = new Vector3(relativePos.x, 0f, relativePos.z);
            float r = flatPos.magnitude;
            float h = relativePos.y;

            if (r < 0.01f) r = 0.01f; 
            float gravityForce = Mathf.Abs(Physics.gravity.y) * drop.rb.mass;
            drop.rb.AddForce(Vector3.up * (liftForce + gravityForce), ForceMode.Force);
            
            Vector3 tangentDir = new Vector3(-relativePos.z, 0f, relativePos.x) / r;
            float currentWindForce = windForceBase + (windForcePerHeight * Mathf.Max(0, h));
            drop.rb.AddForce(tangentDir * currentWindForce, ForceMode.Force);

            Vector3 inwardDir = -flatPos / r;
            drop.rb.AddForce(inwardDir * inwardForce, ForceMode.Force);
        }
    }

    void SpawnDroplet()
    {
        if (dropletPrefab == null) return;

        GameObject newDrop;

        if (pooledDroplets.Count > 0)
        {
            newDrop = pooledDroplets[0];
            pooledDroplets.RemoveAt(0);
            newDrop.SetActive(true);
            newDrop.transform.position = transform.position;
        }
        else
        {
            newDrop = Instantiate(dropletPrefab, transform.position, Quaternion.identity);
            newDrop.transform.SetParent(this.transform); 
        }

        Rigidbody rb = newDrop.GetComponent<Rigidbody>();
        
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        Vector3 randomDir = Quaternion.Euler(
            Random.Range(-coneAngle, coneAngle),
            Random.Range(0f, 360f),
            Random.Range(-coneAngle, coneAngle)
        ) * Vector3.up;

        rb.linearVelocity = randomDir * startSpeed;

        activeDroplets.Add(new Droplet 
        { 
            rb = rb, 
            deathTime = Time.time + dropletLifetime 
        });
    }

}
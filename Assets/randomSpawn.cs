//makes for worse game design if crates are randomly spawned, so this is commented out for now.

/*
// Random crate spawning skeleton. Call StartCoroutine(SpawnCratesAtStart()) from Start() to enable.
// The virtual horizontal spawn plane is centered above the landing zone.
[SerializeField, Min(0)] int minCrateCount = 3;
[SerializeField, Min(0)] int maxCrateCount = 8;
[SerializeField] Vector2 spawnPlaneSize = new Vector2(30f, 30f);
[SerializeField, Min(0f)] float spawnHeightAboveLandingZone = 20f;
[SerializeField, Min(0f)] float spawnInterval = 0.2f;

IEnumerator SpawnCratesAtStart()
{
    int minCount = Mathf.Max(0, minCrateCount);
    int maxCount = Mathf.Max(minCount, maxCrateCount);
    int count = Random.Range(minCount, maxCount + 1);
    Vector3 planeCenter = transform.position +
        Vector3.up * spawnHeightAboveLandingZone;

    for (int i = 0; i < count; i++)
    {
        Vector3 spawnPosition = planeCenter + new Vector3(
            Random.Range(-spawnPlaneSize.x * 0.5f, spawnPlaneSize.x * 0.5f),
            0f,
            Random.Range(-spawnPlaneSize.y * 0.5f, spawnPlaneSize.y * 0.5f));

        GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        crate.name = $"Crate {i + 1}";
        crate.tag = "crate";
        crate.transform.position = spawnPosition;
        crate.AddComponent<Rigidbody>();

        if (spawnInterval > 0f)
            yield return new WaitForSeconds(spawnInterval);
    }

    crates = GameObject.FindGameObjectsWithTag("crate");
}
*/
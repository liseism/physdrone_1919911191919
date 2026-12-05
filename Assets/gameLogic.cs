using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class gameLogic : MonoBehaviour
{
    readonly Dictionary<GameObject, HashSet<Collider>> crateCollidersInZone =
        new Dictionary<GameObject, HashSet<Collider>>();

    GameObject[] crates;
    SpringBand[] springBands;
    float startTime;
    float finishTime;
    float deliveryMessageUntil;
    float nextDeliveryMessageTime;
    bool hasWon;
    bool hasLost;
    string deliveryMessage;
    GUIStyle timerStyle;
    GUIStyle winStyle;
    GUIStyle deliveryStyle;

    void Start()
    {
        if (GetComponent<Collider>() == null)
        {
            Debug.LogError("Game logic needs to be attached to the landing zone collider.", this);
            enabled = false;
            return;
        }

        crates = GameObject.FindGameObjectsWithTag("crate");
        springBands = FindObjectsByType<SpringBand>();
        startTime = Time.time;
    }

    void Update()
    {
        if (hasWon || hasLost)
            return;

        foreach (SpringBand springBand in springBands)
        {
            if (springBand != null && springBand.HasBrokenSegment)
            {
                GameOver();
                return;
            }
        }
    }

    void OnTriggerEnter(Collider other)
    {
        TrackCrateCollider(other);
    }

    void OnTriggerStay(Collider other)
    {
        TrackCrateCollider(other);
    }

    void OnTriggerExit(Collider other)
    {
        GameObject crate = FindCrate(other.transform);
        if (crate == null || !crateCollidersInZone.TryGetValue(crate, out HashSet<Collider> colliders))
            return;

        colliders.Remove(other);
        if (colliders.Count == 0)
            crateCollidersInZone.Remove(crate);
    }

    void TrackCrateCollider(Collider other)
    {
        if (hasWon || hasLost)
            return;

        GameObject crate = FindCrate(other.transform);
        if (crate == null)
            return;

        if (!crateCollidersInZone.TryGetValue(crate, out HashSet<Collider> colliders))
        {
            colliders = new HashSet<Collider>();
            crateCollidersInZone.Add(crate, colliders);
        }

        bool isNewDelivery = colliders.Count == 0;
        colliders.Add(other);
        CheckForWin();

        if (isNewDelivery && !hasWon && Time.time >= nextDeliveryMessageTime)
        {
            deliveryMessage = "Crate delivered!";
            deliveryMessageUntil = Time.time + 2f;
            nextDeliveryMessageTime = Time.time + 4f;
        }
    }

    GameObject FindCrate(Transform candidate)
    {
        while (candidate != null)
        {
            if (candidate.CompareTag("crate"))
                return candidate.gameObject;

            candidate = candidate.parent;
        }

        return null;
    }

    void CheckForWin()
    {
        if (crates.Length == 0)
            return;

        foreach (GameObject crate in crates)
        {
            if (crate != null &&
                (!crateCollidersInZone.TryGetValue(crate, out HashSet<Collider> colliders) ||
                 colliders.Count == 0))
                return;
        }

        hasWon = true;
        finishTime = Time.time - startTime;

        int nextSceneIndex = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextSceneIndex < SceneManager.sceneCountInBuildSettings)
            StartCoroutine(LoadNextSceneAfterDelay(nextSceneIndex));
    }

    int GetRemainingCrateCount()
    {
        int remaining = 0;
        foreach (GameObject crate in crates)
        {
            if (crate != null &&
                (!crateCollidersInZone.TryGetValue(crate, out HashSet<Collider> colliders) ||
                 colliders.Count == 0))
                remaining++;
        }

        return remaining;
    }

    void OnGUI()
    {
        if (timerStyle == null)
        {
            timerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            winStyle = new GUIStyle(timerStyle)
            {
                fontSize = 48
            };
            deliveryStyle = new GUIStyle(timerStyle)
            {
                fontSize = 20
            };
        }

        float elapsedTime = hasWon || hasLost ? finishTime : Time.time - startTime;
        int minutes = Mathf.FloorToInt(elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(elapsedTime % 60f);
        GUI.Label(new Rect(0f, 0f, Screen.width, 32f),
            $"Scene: {SceneManager.GetActiveScene().name}", deliveryStyle);
        GUI.Label(new Rect(0f, 32f, Screen.width, 48f),
            $"Time: {minutes:00}:{seconds:00}", timerStyle);

        GUI.Label(new Rect(0f, 80f, Screen.width, 32f),
            $"Crates remaining: {GetRemainingCrateCount()}", deliveryStyle);

        if (!hasWon && Time.time < deliveryMessageUntil)
            GUI.Label(new Rect(0f, 112f, Screen.width, 32f), deliveryMessage, deliveryStyle);

        if (hasWon)
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "You Win!", winStyle);
        else if (hasLost)
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "Game Over!", winStyle);
    }

    void GameOver()
    {
        hasLost = true;
        finishTime = Time.time - startTime;
        deliveryMessageUntil = 0f;
        StartCoroutine(RestartAfterDelay());
    }

    IEnumerator RestartAfterDelay()
    {
        yield return new WaitForSecondsRealtime(5f);

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    IEnumerator LoadNextSceneAfterDelay(int sceneBuildIndex)
    {
        yield return new WaitForSecondsRealtime(5f);

        SceneManager.LoadScene(sceneBuildIndex);
    }
}

using System.Collections.Generic;
using UnityEngine;

public class gameLogic : MonoBehaviour
{
    readonly Dictionary<GameObject, HashSet<Collider>> crateCollidersInZone =
        new Dictionary<GameObject, HashSet<Collider>>();

    GameObject[] crates;
    float startTime;
    float finishTime;
    bool hasWon;
    GUIStyle timerStyle;
    GUIStyle winStyle;

    void Start()
    {
        if (GetComponent<Collider>() == null)
        {
            Debug.LogError("Game logic needs to be attached to the landing zone collider.", this);
            enabled = false;
            return;
        }

        crates = GameObject.FindGameObjectsWithTag("crate");
        startTime = Time.time;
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
        if (hasWon)
            return;

        GameObject crate = FindCrate(other.transform);
        if (crate == null)
            return;

        if (!crateCollidersInZone.TryGetValue(crate, out HashSet<Collider> colliders))
        {
            colliders = new HashSet<Collider>();
            crateCollidersInZone.Add(crate, colliders);
        }

        colliders.Add(other);
        CheckForWin();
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
        }

        float elapsedTime = hasWon ? finishTime : Time.time - startTime;
        int minutes = Mathf.FloorToInt(elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(elapsedTime % 60f);
        GUI.Label(new Rect(0f, 16f, Screen.width, 48f),
            $"Time: {minutes:00}:{seconds:00}", timerStyle);

        if (hasWon)
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "You Win!", winStyle);
    }
}

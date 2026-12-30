using System.Collections;
using Core.Utils;
using UnityEngine;

// NOTE / PLACEHOLDER: The door transition and glowing floor exit button are temporary placeholders.
// They might not work consistently right now because the room maps do not yet follow the full Notion design structure.
// Once the maps and room layouts are updated according to the Notion design, this feature will be fully implemented and refined.
public class RoomDoorTransition : MonoBehaviour
{
    [Header("Door")]
    [Tooltip("The door's look. Pivot on the floor in the doorway, width along X, +Z into the room. Its colliders are ignored.")]
    [SerializeField] private GameObject doorPrefab;
    [SerializeField] private float doorMoveTime = 0.6f;

    [Header("Walk")]
    [SerializeField] private float walkDistance = 1f;

    // NOTE / PLACEHOLDER: The glowing floor exit button (mark) is a temporary placeholder.
    // It might not work consistently right now because room maps do not yet follow the full Notion design structure.
    // Once the room layouts and dimensions are finalized according to Notion, this feature will be fully implemented and refined.
    [Header("Exit Mark / Floor Button")]
    [Tooltip("The floor button's look, glow included. Pivot on the floor. Its colliders are ignored.")]
    [SerializeField] private GameObject markPrefab;
    [Tooltip("Size of the area that triggers the exit. Match it to the model.")]
    [SerializeField] private float markRadius = 0.6f;
    [Min(2f)]
    [SerializeField] private float triggerHeight = 6f;
    [SerializeField] private float triggerCenterHeight = 2.5f;

    [Header("Fade")]
    [SerializeField] private float fadeInTime = 0.6f;
    [SerializeField] private float fadeOutTime = 0.6f;

    private WaveManager waveManager;
    private Player player;
    private Transform door;
    private float doorHeight;
    private GameObject mark; // Floor glowing exit button
    private bool exitOpen;
    private bool leaving;
    private bool steppedOffMark;

    public void Bind(WaveManager targetWaveManager)
    {
        waveManager = targetWaveManager;
        if (waveManager == null) return;

        waveManager.HoldUntilBegin();
        // Keeps the room's no-spawn zone on this door, wherever the door or the room sits.
        waveManager.SetDoorPosition(transform.position);
    }

    private void OnEnable()
    {
        WaveManager.OnRoomCompleted += OpenExit;
    }

    private void OnDisable()
    {
        WaveManager.OnRoomCompleted -= OpenExit;
    }

    private IEnumerator Start()
    {
        Rigidbody body = gameObject.GetOrAddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        BuildDoor();
        BuildMark();
        player = FindFirstObjectByType<Player>();

        ScreenFader.Instance.Set(1f);
        if (player != null)
        {
            Lock(true);
            Teleport(transform.position + transform.forward * StartInset(), transform.forward);
        }

        ScreenFader.Instance.FadeTo(0f, fadeInTime);
        if (player != null) yield return Walk(transform.forward, walkDistance - StartInset());
        yield return MoveDoor(false);
        if (player != null) Lock(false);

        if (waveManager != null) waveManager.Begin();
        else
        {
            ShopManager shop = FindFirstObjectByType<ShopManager>();
            if (shop != null)
            {
                while(!shop.IsShopOpen){
                    yield return null;
                }
                while(shop.IsShopOpen){
                    yield return null;
                }
            }
            // A room without waves (the shop): the intro leaves the player on the exit mark, so the exit
            // only opens once they've stepped off, or standing still would walk them straight out.
            while (player != null && !leaving && FlatDistance(player.transform.position, mark.transform.position) < markRadius * 2f) yield return null;
            OpenExit();
        }
    }

    private void OpenExit()
    {
        if (exitOpen || this == null) return;
        exitOpen = true;
        StartCoroutine(RaiseDoorAndMark());
    }

    private IEnumerator RaiseDoorAndMark()
    {
        yield return MoveDoor(true);
        mark.SetActive(true);
    }

    // NOTE / PLACEHOLDER: Stepping onto the glowing floor exit button triggers this transition.
    // This is a placeholder until room layouts match Notion specifications.
    private void OnTriggerStay(Collider other)
    {
        // The exit mark sits where the walk-in ends, so it only counts once the player has stepped off it.
        if (!mark.activeSelf || leaving || !steppedOffMark || !IsPlayerBody(other)) return;
        StartCoroutine(Leave());
    }

    private void OnTriggerExit(Collider other)
    {
        // Only the body counts: the player's weapon hitboxes are triggers too and swing in and out while standing still.
        if (IsPlayerBody(other)) steppedOffMark = true;
    }

    private static bool IsPlayerBody(Collider other)
    {
        return other is CharacterController && other.GetComponentInParent<Player>() != null;
    }

    private IEnumerator Leave()
    {
        leaving = true;
        mark.SetActive(false);

        if (player != null) Lock(true);
        Coroutine fade = ScreenFader.Instance.FadeTo(1f, fadeOutTime);
        if (player != null) yield return Walk(-transform.forward, walkDistance - StartInset());
        yield return fade;

        MapBehaviour map = FindFirstObjectByType<MapBehaviour>();
        bool nextRoom = map != null && map.HasNextRoom;
        if (map != null) map.LeaveRoom();
        else SceneController.Instance?.UnloadLevel();

        if (!nextRoom && ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, fadeInTime);
    }

    private IEnumerator Walk(Vector3 direction, float distance)
    {
        if (player == null) yield break;
        Vector3 start = player.transform.position;
        float timeout = distance / Mathf.Max(player.speed, 0.1f) * 2f + 0.5f;

        if (player.Locomotion != null) player.Locomotion.UpdateFromInput(new Vector2(direction.x, direction.z));
        for (float t = 0f; t < timeout && player != null && FlatDistance(start, player.transform.position) < distance; t += Time.deltaTime)
        {
            yield return null;
        }
        if (player != null && player.Locomotion != null) player.Locomotion.UpdateFromInput(Vector2.zero);
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    private IEnumerator MoveDoor(bool raised)
    {
        Vector3 from = door.localPosition;
        Vector3 to = DoorPosition(raised);
        for (float t = 0f; t < doorMoveTime; t += Time.deltaTime)
        {
            door.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / doorMoveTime));
            yield return null;
        }
        door.localPosition = to;
    }

    private Vector3 DoorPosition(bool raised)
    {
        return new Vector3(0f, raised ? 0f : -doorHeight - 0.05f, 0f);
    }

    private void Lock(bool locked)
    {
        if (locked)
        {
            if (player.currentState == Player.PlayerState.Attacking || player.currentState == Player.PlayerState.SpecialAttacking)
            {
                player.Weapon?.ResetCombo();
            }
            player.SwitchState(Player.PlayerState.Idle);
            player.Locomotion.ResetToIdle();
        }

        player.InputLocked = locked;
    }

    private float StartInset()
    {
        return (player.controller != null ? player.controller.radius : 0.5f) + 0.05f;
    }

    private void Teleport(Vector3 position, Vector3 facing)
    {
        CharacterController controller = player.controller;
        if (controller != null) controller.enabled = false;
        player.transform.position = new Vector3(position.x, player.transform.position.y, position.z);
        // Snapped, not eased, and before the listeners: they reset to the player's new facing.
        facing.y = 0f;
        if (facing != Vector3.zero) player.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
        if (controller != null) controller.enabled = true;
        foreach (ITeleportListener listener in player.GetComponentsInChildren<ITeleportListener>()) listener.OnTeleported(); // e.g. the scarf's cloth
    }

    private void BuildDoor()
    {
        door = SpawnLook(doorPrefab, "Door").transform;
        door.localPosition = Vector3.zero;

        // The door sinks by its own height, so a taller model still disappears into the floor.
        float top = transform.position.y;
        foreach (Renderer part in door.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, part.bounds.max.y);
        doorHeight = (top - transform.position.y) / transform.lossyScale.y;
    }

    // NOTE / PLACEHOLDER: This places the floor button and its trigger.
    // This is a placeholder and might not work consistently right now because the room maps do not yet follow the full Notion design structure.
    // Once the room layouts and dimensions are finalized according to Notion, this feature will be fully implemented and refined.
    private void BuildMark()
    {
        mark = SpawnLook(markPrefab, "ExitMark");
        mark.transform.localPosition = Vector3.forward * walkDistance + Vector3.up * 0.02f;

        BoxCollider zone = new GameObject("Trigger").AddComponent<BoxCollider>();
        zone.transform.SetParent(transform, false);
        ConfigureExitTrigger(zone, mark.transform.localPosition);

        mark.SetActive(false);
    }

    private GameObject SpawnLook(GameObject prefab, string objectName)
    {
        GameObject look;
        if (prefab != null)
        {
            look = Instantiate(prefab, transform, false);
        }
        else
        {
            Debug.LogWarning($"[RoomDoorTransition] No prefab for {objectName}: it will be invisible.", this);
            look = new GameObject();
            look.transform.SetParent(transform, false);
        }

        look.name = objectName;
        // Only the look comes from the prefab: a solid collider would block the walk through the door.
        foreach (Collider solid in look.GetComponentsInChildren<Collider>(true)) Destroy(solid);
        return look;
    }

    public void ConfigureExitTrigger(BoxCollider zone, Vector3 markLocalPosition)
    {
        float height = Mathf.Max(2f, triggerHeight);
        zone.transform.localPosition = markLocalPosition + Vector3.up * triggerCenterHeight;
        zone.size = new Vector3(markRadius * 2f, height, markRadius * 2f);
        zone.isTrigger = true;
    }
}

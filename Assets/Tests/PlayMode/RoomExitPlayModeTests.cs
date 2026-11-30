using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>The room exit takes its looks from the door and floor button prefabs.</summary>
public class RoomExitPlayModeTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject _doorLook, _buttonLook, _exit;

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        Object.Destroy(_doorLook);
        Object.Destroy(_buttonLook);
        Object.Destroy(_exit);
    }

    [UnityTest]
    public IEnumerator TheExitShowsThePrefabs_WithoutColliders_AndSinksTheDoorByItsHeight()
    {
        // A 4 m tall stand-in door with its pivot on the floor, and a button, both with solid colliders.
        _doorLook = new GameObject("DoorLook");
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.transform.SetParent(_doorLook.transform, false);
        slab.transform.localPosition = new Vector3(0f, 2f, 0f);
        slab.transform.localScale = new Vector3(1f, 4f, 1f);
        _doorLook.transform.position = new Vector3(500f, 0f, 500f);
        _buttonLook = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _buttonLook.transform.position = new Vector3(510f, 0f, 500f);

        _exit = new GameObject("Exit");
        _exit.SetActive(false);
        RoomDoorTransition exit = _exit.AddComponent<RoomDoorTransition>();
        Set(exit, "doorPrefab", _doorLook);
        Set(exit, "markPrefab", _buttonLook);
        Set(exit, "doorMoveTime", 0.05f);
        _exit.SetActive(true);

        // A room without waves closes the door, then opens the exit again.
        yield return new WaitForSecondsRealtime(0.6f);

        Transform door = _exit.transform.Find("Door");
        Transform button = _exit.transform.Find("ExitMark");
        Assert.IsNotNull(door);
        Assert.IsNotNull(button);
        Assert.IsTrue(button.gameObject.activeSelf, "the button shows once the exit is open");
        Assert.AreEqual(0f, door.localPosition.y, 0.001f, "an open door stands on the floor");
        Assert.IsEmpty(door.GetComponentsInChildren<Collider>(true));
        Assert.IsEmpty(button.GetComponentsInChildren<Collider>(true));

        var closed = (Vector3)typeof(RoomDoorTransition).GetMethod("DoorPosition", Hidden).Invoke(exit, new object[] { false });
        Assert.AreEqual(-4.05f, closed.y, 0.01f, "the whole model sinks out of sight");
    }

    private static void Set(RoomDoorTransition exit, string field, object value) =>
        typeof(RoomDoorTransition).GetField(field, Hidden).SetValue(exit, value);
}

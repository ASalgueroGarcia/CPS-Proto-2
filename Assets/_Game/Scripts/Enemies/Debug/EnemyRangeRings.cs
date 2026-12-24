#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>
/// Rings on the floor around an enemy, visible in the Game view: gold where it notices the player,
/// red where it attacks, cream where it gives up the chase. A separate object: a renderer inside
/// the enemy could be picked up as its body.
/// </summary>
public class EnemyRangeRings : MonoBehaviour
{
    private const int Points = 72;
    private const float Height = 0.08f;
    private const float Width = 0.07f;

    private static readonly Color DetectionColor = new Color(0.98f, 0.72f, 0.2f);
    private static readonly Color AttackColor = new Color(0.85f, 0.1f, 0.12f);
    private static readonly Color LeashColor = new Color(0.94f, 0.89f, 0.78f);

    private Enemy _enemy;
    private Material _material;
    private LineRenderer _detection;
    private LineRenderer _attack;
    private LineRenderer _leash;

    public static EnemyRangeRings Create(Enemy enemy)
    {
        var rings = new GameObject($"~ Ranges of {enemy.name}").AddComponent<EnemyRangeRings>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rings.gameObject, enemy.gameObject.scene);
        rings._enemy = enemy;
        rings._material = new Material(Shader.Find("Sprites/Default"));
        rings._detection = rings.NewRing(DetectionColor);
        rings._attack = rings.NewRing(AttackColor);
        rings._leash = rings.NewRing(LeashColor);
        rings.LateUpdate();
        return rings;
    }

    private void LateUpdate()
    {
        if (_enemy == null)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = _enemy.transform.position + Vector3.up * Height;
        EnemySettings settings = _enemy.Settings;
        float reach = _enemy.AttackStrategy is IEnemyAttackList attacks ? attacks.AttackReach : settings.attackRange;

        Draw(_detection, settings.alertRange);
        Draw(_attack, reach);
        Draw(_leash, settings.awarenessIsPermanent ? 0f : settings.alertRange * settings.chaseLeashMultiplier);
    }

    private void OnDestroy() => Destroy(_material);

    private LineRenderer NewRing(Color color)
    {
        var line = new GameObject("Ring").AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.sharedMaterial = _material;
        line.startColor = line.endColor = color;
        line.widthMultiplier = Width;
        line.loop = true;
        line.useWorldSpace = false;
        line.positionCount = Points;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return line;
    }

    private static void Draw(LineRenderer line, float radius)
    {
        line.enabled = radius > 0f;
        if (!line.enabled) return;

        for (int i = 0; i < Points; i++)
        {
            float angle = i * Mathf.PI * 2f / Points;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
        }
    }
}
#endif

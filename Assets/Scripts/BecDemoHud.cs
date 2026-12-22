using System.Globalization;
using UnityEngine;

/// <summary>Read-only diagnostics for the standalone demo. Gameplay input stays in InputManager.</summary>
public sealed class BecDemoHud : MonoBehaviour
{
    [SerializeField] private SoulReactor reactor;
    [SerializeField] private EtherPreaccelerator preaccelerator;
    [SerializeField] private BigEtherCollider colliderLogic;
    [SerializeField] private EctoplasmWallet wallet;
    [SerializeField] private Camera sceneCamera;

    private static readonly CultureInfo NumberCulture = CultureInfo.GetCultureInfo("ru-RU");
    private GUIStyle titleStyle;
    private GUIStyle bodyStyle;
    private GUIStyle stageStyle;

    public void Configure(SoulReactor source, EtherPreaccelerator accelerator,
        BigEtherCollider collider, EctoplasmWallet ectoplasmWallet, Camera camera)
    {
        reactor = source;
        preaccelerator = accelerator;
        colliderLogic = collider;
        wallet = ectoplasmWallet;
        sceneCamera = camera;
    }

    private void OnGUI()
    {
        if (colliderLogic == null || wallet == null)
        {
            return;
        }

        EnsureStyles();
        float width = Mathf.Min(430f, Screen.width - 24f);
        Rect panel = new Rect(12f, 12f, width, 202f);
        GUI.Box(panel, GUIContent.none);
        GUILayout.BeginArea(new Rect(panel.x + 14f, panel.y + 10f, width - 28f, panel.height - 16f));
        GUILayout.Label("Большой Эфирный Коллайдер", titleStyle);
        GUILayout.Label("ЛКМ / пробел: удерживать для разгона, отпустить для столкновения.", bodyStyle);
        GUILayout.Space(6f);
        GUILayout.Label("БЭК: " + ColliderStateName(colliderLogic.State), bodyStyle);
        GUILayout.Label("Мощность: " + Number(colliderLogic.CurrentPower)
            + "  /  эффективный диапазон: " + Number(colliderLogic.EffectiveRange), bodyStyle);
        GUILayout.Label("Эктоплазма: " + wallet.Balance.ToString("N2", NumberCulture)
            + "    Столкновения: " + wallet.CollisionCount.ToString("N0", NumberCulture), bodyStyle);
        GUILayout.Label("Для столкновения удерживай действие хотя бы 0,3 с после загрузки душ.", bodyStyle);
        GUILayout.EndArea();

        DrawStageLabel(reactor != null ? reactor.transform : null, -1.25f,
            "1. Реактор\n" + ReactorStateName());
        DrawStageLabel(preaccelerator != null ? preaccelerator.transform : null, -1.65f,
            "2. Предускоритель\n" + PreacceleratorStateName());
        DrawStageLabel(colliderLogic.transform, -2.5f,
            "3. БЭК → столкновение\n" + ColliderStateName(colliderLogic.State));
    }

    private void EnsureStyles()
    {
        if (titleStyle != null)
        {
            return;
        }

        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        stageStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.85f, 0.94f, 1f) }
        };
    }

    private void DrawStageLabel(Transform stage, float verticalOffset, string label)
    {
        if (stage == null || sceneCamera == null)
        {
            return;
        }

        Vector3 point = sceneCamera.WorldToScreenPoint(stage.position + Vector3.up * verticalOffset);
        if (point.z <= 0f)
        {
            return;
        }

        GUI.Box(new Rect(point.x - 118f, Screen.height - point.y - 14f, 236f, 48f), label, stageStyle);
    }

    private static string Number(float value)
    {
        return value.ToString("N2", NumberCulture);
    }

    private static string ColliderStateName(BECState state)
    {
        switch (state)
        {
            case BECState.WaitingForSouls: return "ожидание душ";
            case BECState.Accelerating: return "разгон";
            case BECState.Colliding: return "сведение душ к точке столкновения";
            default: return "ожидание первого действия";
        }
    }

    private string ReactorStateName()
    {
        if (reactor == null) return string.Empty;
        switch (reactor.State)
        {
            case ReactorState.Creating: return "создание " + (reactor.StateProgress * 100f).ToString("N0") + "%";
            case ReactorState.WaitingForSpawn: return "ожидание события появления душ";
            case ReactorState.Holding: return "души в ловушках";
            case ReactorState.Transferring: return "передача душ";
            default: return "пусто";
        }
    }

    private string PreacceleratorStateName()
    {
        if (preaccelerator == null) return string.Empty;
        switch (preaccelerator.State)
        {
            case PreacceleratorState.WaitingForSouls: return "ожидание душ";
            case PreacceleratorState.Accelerating: return "готовность через " + Number(preaccelerator.TimeToReady) + " с";
            case PreacceleratorState.Ready: return "готов, ожидание запроса";
            case PreacceleratorState.AligningForTransfer: return "движение к точке выхода";
            default: return "пусто";
        }
    }
}

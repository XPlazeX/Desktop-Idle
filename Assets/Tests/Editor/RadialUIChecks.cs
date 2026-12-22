#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Play Mode integration checks on temporary managers, prefabs and builders.</summary>
public static class RadialUIChecks
{
    [MenuItem("Tools/BEC/Run Radial UI Checks")]
    public static void RunChecks()
    {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Enter Play Mode in an empty scene before running Radial UI Checks (Awake/OnEnable/OnDisable are required).");
        Action[] checks =
        {
            StatsMenuOpensWithoutSoulsWithSeparateViewRoot,
            CatalogAndInitialGeneration,
            GenerationSwitchWaitsAndLatestRequestWins,
            ZeroDurationSwitchAndEmptyGeneration,
            SwitchingMenusCancelsPendingLayouts,
            HoverOwnershipAndClose,
            GenerationInfoMasksLockedSoulsAndOwnsHover,
            CloseConditionsCancelPendingLayouts,
            RightClickProtectsButtonsButNotCoveringGraphics,
            LeftClickDismissesOutsideButPreservesOpeningClick,
            SoulPurchaseAndSelection,
            UpgradeRequirementsAndCapsRefresh
        };
        foreach (Action check in checks)
        {
            check();
            Debug.Log("Radial UI check passed: " + check.Method.Name);
        }
        Debug.Log("Radial UI checks passed: " + checks.Length + "/" + checks.Length + ".");
    }

    private static void StatsMenuOpensWithoutSoulsWithSeparateViewRoot()
    {
        var root = new GameObject("Standalone stats UI check") { hideFlags = HideFlags.HideAndDontSave };
        root.SetActive(false);
        StatsProfile profile = ScriptableObject.CreateInstance<StatsProfile>();
        StatDefinition definition = ScriptableObject.CreateInstance<StatDefinition>();
        try
        {
            var logic = new GameObject("Stats UI Logic");
            logic.transform.SetParent(root.transform, false);
            var panel = new GameObject("Hologram Root");
            panel.transform.SetParent(root.transform, false);
            var group = new GameObject("Stats Radial Group", typeof(RectTransform), typeof(CanvasGroup));
            group.transform.SetParent(root.transform, false);
            var prefab = new GameObject("Stat button prefab", typeof(RectTransform));
            prefab.transform.SetParent(root.transform, false);
            StatUpgradeButton buttonPrefab = prefab.AddComponent<StatUpgradeButton>();
            prefab.SetActive(false);

            Upgrades upgrades = root.AddComponent<Upgrades>();
            upgrades.Configure(profile);
            EctoplasmWallet wallet = root.AddComponent<EctoplasmWallet>();
            StatDetailedUI info = logic.AddComponent<StatDetailedUI>();
            Set(info, "viewRoot", panel);
            RadialUILayoutBuilder builder = logic.AddComponent<RadialUILayoutBuilder>();
            Set(builder, "canvasGroup", group.GetComponent<CanvasGroup>());
            Set(builder, "placementDuration", 0f);
            StatsProgressUIManager manager = logic.AddComponent<StatsProgressUIManager>();
            Set(manager, "upgrades", upgrades);
            Set(manager, "ectoplasmWallet", wallet);
            Set(manager, "layoutBuilder", builder);
            Set(manager, "buttonPrefab", buttonPrefab);
            Set(manager, "detailedUI", info);
            Set(manager, "statDefinitions", new[] { definition });

            root.SetActive(true);
            Require(logic.activeInHierarchy && manager.isActiveAndEnabled && !panel.activeSelf,
                "Hiding the detail panel disabled its manager or builder.");
            manager.Open();
            Require(manager.IsOpen && builder.InstanceCount == 1, "Standalone stats menu did not open without a soul subsystem.");
            StatUpgradeButton button = group.GetComponentInChildren<StatUpgradeButton>();
            button.UpdateInfo();
            Require(panel.activeSelf && manager.IsOpen, "Showing the separate panel closed the menu.");
            button.HideInfo();
            Require(!panel.activeSelf && logic.activeInHierarchy, "Pointer exit disabled stats UI logic.");
            manager.CloseImmediately();
            Require(!panel.activeSelf && logic.activeInHierarchy && builder.InstanceCount == 0, "Closing the stats menu disabled its logic.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(profile);
            UnityEngine.Object.DestroyImmediate(definition);
        }
    }

    private static void CatalogAndInitialGeneration()
    {
        using (var f = new Fixture())
        {
            Require(f.Progress.GetSeniorUnlockedSoulData() == f.Third, "Capacity overrode the senior soul's generation.");
            List<SoulData> catalog = f.Progress.GetSoulDatasForGeneration(3);
            Require(catalog.Count == 2 && catalog[0] == f.Third && catalog[1] == f.ThirdLocked,
                "Generation catalog lost locked souls, order, or duplicate filtering.");
            f.Progress.SelectSoul(f.First.Id);
            f.Souls.Open();
            Require(f.Generations.InstanceCount == 3 && f.Souls.SelectedGeneration == 3,
                "Menu did not open at the highest unlocked soul generation.");
            Require(f.SoulBuilder.InstanceCount == 2, "Wrong initial soul count.");
            Require(f.Progress.SelectedSoul == f.First, "Opening a menu changed the selected soul.");
            SoulGenerationButton[] buttons = f.Generations.GetComponentsInChildren<SoulGenerationButton>();
            Require(!Selected(buttons[0]) && !Selected(buttons[1]) && Selected(buttons[2]), "Generation highlight is incorrect.");
            f.Upgrades.SetNextStatLevel(StatType.Generation);
            Require(f.Generations.InstanceCount == 4, "Generation upgrades did not refresh the open menu.");
        }
    }

    private static void GenerationSwitchWaitsAndLatestRequestWins()
    {
        using (var f = new Fixture())
        {
            f.Souls.Open();
            f.Souls.SelectGeneration(1);
            f.Souls.SendMessage("Update");
            Require(f.SoulBuilder.IsClearing && f.SoulBuilder.InstanceCount == 2, "Old souls disappeared before the close animation.");
            f.SoulBuilder.Tick(0.1f);
            f.Souls.SelectGeneration(2);
            f.SoulBuilder.Tick(0.16f);
            Require(!f.SoulBuilder.IsClearing && f.SoulBuilder.InstanceCount == 0, "Rapid clicks restarted the close animation.");
            f.Souls.SendMessage("Update");
            Require(f.Souls.SelectedGeneration == 2 && f.SoulBuilder.InstanceCount == 1, "The last generation request was not applied.");
            SoulBuyButton button = f.SoulBuilder.GetComponentInChildren<SoulBuyButton>();
            Require((SoulData)Get(button, "_soulData") == f.Second, "A stale generation was built.");
        }
    }

    private static void ZeroDurationSwitchAndEmptyGeneration()
    {
        using (var f = new Fixture())
        {
            Set(f.SoulBuilder, "clearDuration", 0f);
            f.Souls.Open();
            f.Souls.SelectGeneration(1);
            f.Souls.SendMessage("Update");
            Require(f.SoulBuilder.InstanceCount == 1, "Zero-duration clear stalled the next layout.");
            f.Upgrades.SetNextStatLevel(StatType.Generation);
            f.Souls.SelectGeneration(4);
            f.Souls.SendMessage("Update");
            Require(f.SoulBuilder.InstanceCount == 0, "Empty generation retained souls from a previous generation.");
        }
    }

    private static void SwitchingMenusCancelsPendingLayouts()
    {
        using (var f = new Fixture())
        {
            f.Souls.Open();
            f.Souls.SelectGeneration(1);
            f.Stats.Open();
            Require(!f.Souls.IsOpen && f.Stats.IsOpen && f.SoulBuilder.InstanceCount == 0 && f.Generations.InstanceCount == 0,
                "Opening another menu left the previous layout visible.");
            f.Souls.SendMessage("Update");
            Require(f.SoulBuilder.InstanceCount == 0, "A closed menu rebuilt pending souls.");
            f.Stats.Close();
            Require(f.StatBuilder.IsClearing, "Close skipped its animation.");
            f.Souls.Open();
            Require(f.StatBuilder.InstanceCount == 0, "A closing menu lost ownership of its visible remnants.");
            f.Souls.Toggle();
            f.Souls.Toggle();
            Require(f.Souls.IsOpen && f.SoulBuilder.InstanceCount == 2, "Rapid close/reopen broke the layout.");
            f.Root.SetActive(false);
            Require(!f.Souls.IsOpen && f.SoulBuilder.InstanceCount == 0, "Disabling the manager left a pending layout.");
        }
    }

    private static void HoverOwnershipAndClose()
    {
        using (var f = new Fixture())
        {
            f.Souls.Open();
            SoulBuyButton[] buttons = f.SoulBuilder.GetComponentsInChildren<SoulBuyButton>();
            buttons[0].UpdateInfo();
            Require(f.SoulInfo.gameObject.activeSelf, "Pointer enter did not show soul info.");
            buttons[1].UpdateInfo();
            buttons[0].HideInfo();
            Require(f.SoulInfo.gameObject.activeSelf, "A stale pointer exit hid another button's info.");
            buttons[1].HideInfo();
            Require(!f.SoulInfo.gameObject.activeSelf, "Pointer exit left soul info open.");
            buttons[0].UpdateInfo();
            f.Stats.Open();
            Require(!f.SoulInfo.gameObject.activeSelf, "Menu switch left a tooltip open.");
            StatUpgradeButton stat = f.StatBuilder.GetComponentInChildren<StatUpgradeButton>();
            stat.UpdateInfo();
            Require(f.StatInfo.gameObject.activeSelf, "Stat pointer enter did not show info.");
            f.Stats.Close();
            Require(!f.StatInfo.gameObject.activeSelf, "Close left stat info open.");
        }
    }

    private static void GenerationInfoMasksLockedSoulsAndOwnsHover()
    {
        using (var f = new Fixture())
        {
            Set(f.GenerationInfo, "generationNames", new[] { "Первое", "Второе", "Третье" });
            f.Souls.Open();
            SoulGenerationButton generation = f.Generations.GetComponentsInChildren<SoulGenerationButton>()[2];
            SoulBuyButton soul = f.SoulBuilder.GetComponentInChildren<SoulBuyButton>();
            generation.UpdateInfo();
            Require(f.GenerationInfo.gameObject.activeSelf && !f.SoulInfo.gameObject.activeSelf, "Generation hover did not show its own panel.");
            Require(f.GenerationInfo.GetGenerationName(3) == "Третье" && f.GenerationInfo.SoulList == "-third\n-???",
                "Generation info revealed a locked soul or changed catalog order.");
            f.Progress.UnlockSoul(f.ThirdLocked.Id, false);
            Require(f.GenerationInfo.SoulList == "-third\n-third_locked", "Unlocking a soul did not refresh hovered generation info.");
            soul.UpdateInfo();
            generation.HideInfo();
            Require(!f.GenerationInfo.gameObject.activeSelf && f.SoulInfo.gameObject.activeSelf,
                "A stale generation exit hid the soul panel.");
            generation.UpdateInfo();
            soul.HideInfo();
            Require(f.GenerationInfo.gameObject.activeSelf && !f.SoulInfo.gameObject.activeSelf,
                "A stale soul exit hid the generation panel.");
            f.Souls.SelectGeneration(1);
            Require(f.GenerationInfo.gameObject.activeSelf, "Selecting a generation ended its hover.");
            generation.HideInfo();
            Require(!f.GenerationInfo.gameObject.activeSelf, "Generation exit left its panel visible.");
        }
    }

    private static void CloseConditionsCancelPendingLayouts()
    {
        using (var f = new Fixture())
        {
            RadialMenuCloseController closer = f.Root.AddComponent<RadialMenuCloseController>();
            f.Souls.Open();
            f.Generations.GetComponentInChildren<SoulGenerationButton>().UpdateInfo();
            f.Souls.SelectGeneration(1);
            closer.ProcessInput(true, false, false, true, Vector2.zero);
            Require(!f.Souls.IsOpen && !f.GenerationInfo.gameObject.activeSelf && f.SoulBuilder.IsClearing,
                "Escape did not close the complete menu and its tooltip.");
            f.SoulBuilder.Tick(1f);
            f.Generations.Tick(1f);
            f.Souls.SendMessage("Update");
            Require(f.SoulBuilder.InstanceCount == 0 && f.Generations.InstanceCount == 0, "A dismissed menu rebuilt pending souls.");

            f.Stats.Open();
            closer.ProcessInput(false, true, false, false, Vector2.zero);
            Require(!f.Stats.IsOpen, "Cursor leave did not close the menu.");
            f.Stats.Open();
            closer.ProcessInput(false, false, true, false, Vector2.zero);
            Require(f.Stats.IsOpen, "A click in another window closed the menu without a cursor-leave event.");
            closer.ProcessInput(true, false, true, false, new Vector2(-100f, -100f));
            Require(!f.Stats.IsOpen, "A right click outside buttons did not close the menu.");

            f.StatBuilder.Place(f.Root.transform, (RectTransform)((StatUpgradeButton)Get(f.Stats, "buttonPrefab")).transform, 1, 0f, 0f);
            closer.CloseAll();
            Require(f.StatBuilder.IsClearing, "Standalone builder was not dismissed.");
        }
    }

    private static void RightClickProtectsButtonsButNotCoveringGraphics()
    {
        using (var f = new Fixture())
        {
            RadialMenuCloseController closer = f.Root.AddComponent<RadialMenuCloseController>();
            if (EventSystem.current == null) f.Root.AddComponent<EventSystem>();
            var canvasObject = new GameObject("Pointer check canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(f.Root.transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.GetComponent<Canvas>().sortingOrder = 32767;
            var buttonObject = new GameObject("Unaffordable button", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(canvasObject.transform, false);
            ((RectTransform)buttonObject.transform).sizeDelta = new Vector2(160f, 100f);
            buttonObject.GetComponent<Button>().interactable = false;
            var icon = new GameObject("Button icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(buttonObject.transform, false);
            RectTransform iconRect = (RectTransform)icon.transform;
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.sizeDelta = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            Vector2 position = RectTransformUtility.WorldToScreenPoint(null, iconRect.position);
            f.Stats.Open();
            closer.ProcessInput(true, false, true, false, position);
            Require(f.Stats.IsOpen && closer.IsPointerOverButton(position), "Right click on a button child or disabled Button dismissed the menu.");

            var cover = new GameObject("Covering non-button graphic", typeof(RectTransform), typeof(Image));
            cover.transform.SetParent(canvasObject.transform, false);
            ((RectTransform)cover.transform).sizeDelta = new Vector2(160f, 100f);
            Canvas.ForceUpdateCanvases();
            closer.ProcessInput(true, false, true, false, position);
            Require(!f.Stats.IsOpen, "A button behind a non-button graphic incorrectly prevented closing.");
        }
    }

    private static void LeftClickDismissesOutsideButPreservesOpeningClick()
    {
        using (var f = new Fixture())
        {
            RadialMenuCloseController closer = f.Root.AddComponent<RadialMenuCloseController>();
            Vector2 outside = new Vector2(-100f, -100f);
            f.Stats.Open();
            closer.ProcessInput(true, false, false, false, outside, true);
            Require(f.Stats.IsOpen, "The opener's left click immediately dismissed the menu.");

            // Advance the input frame deterministically, without waiting in this synchronous menu check.
            typeof(RadialMenuUIManager).GetField("_lastOpenRequestFrame", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, Time.frameCount - 1);
            closer.ProcessInput(false, false, false, false, outside, true);
            Require(f.Stats.IsOpen, "A left click outside the game window dismissed the menu.");
            closer.ProcessInput(true, false, false, false, outside, true);
            Require(!f.Stats.IsOpen && f.StatBuilder.IsClearing, "Left click outside buttons did not animate menu closing.");
        }
    }

    private static void SoulPurchaseAndSelection()
    {
        using (var f = new Fixture())
        {
            f.Souls.Open();
            SoulBuyButton[] buttons = f.SoulBuilder.GetComponentsInChildren<SoulBuyButton>();
            buttons[1].TryBuy();
            Require(!f.Progress.IsSoulUnlocked(f.ThirdLocked.Id), "A soul was bought without enough currency.");
            Credit(f.Wallet, 150d);
            buttons[1].UpdateInfo();
            buttons[1].TryBuy();
            Require(f.Progress.IsSoulUnlocked(f.ThirdLocked.Id) && f.Progress.SelectedSoul == f.ThirdLocked,
                "Purchased soul was not unlocked and selected.");
            Require(f.Wallet.Balance == 50d && !Selected(buttons[0]) && Selected(buttons[1]), "Payment or selected highlight is incorrect.");
            Require(f.SoulInfo.gameObject.activeSelf, "Purchase hid the hovered info panel.");
            buttons[0].TryBuy();
            buttons[0].TryBuy();
            Require(f.Wallet.Balance == 50d && f.Progress.SelectedSoul == f.Third && Selected(buttons[0]) && !Selected(buttons[1]),
                "Selecting an unlocked soul charged currency or failed to refresh highlights.");
            Require(!f.Progress.SelectSoul(f.Second.Id), "A locked soul could be selected directly.");
        }
    }

    private static void UpgradeRequirementsAndCapsRefresh()
    {
        using (var f = new Fixture(1))
        {
            Credit(f.Wallet, 1000d);
            f.Stats.Open();
            StatUpgradeButton button = f.StatBuilder.GetComponentInChildren<StatUpgradeButton>();
            Button control = (Button)Get(button, "controllingButton");
            Require(!control.interactable, "Progress-locked upgrade was enabled.");
            button.TryUpgrade();
            Require(f.Upgrades.ChargeSpeedLevel == 0 && f.Wallet.Balance == 1000d, "Locked upgrade spent currency.");
            f.Upgrades.SetNextStatLevel(StatType.EffectiveRange);
            Require(control.interactable, "Another stat's upgrade did not remove the progress lock.");
            button.TryUpgrade();
            Require(f.Upgrades.ChargeSpeedLevel == 1 && !control.interactable, "Upgrade did not reach its generation cap.");
            f.Upgrades.SetNextStatLevel(StatType.Generation);
            Require(control.interactable, "Generation increase did not release a capped upgrade.");
            f.Wallet.TrySpend(f.Wallet.Balance);
            Require(!control.interactable, "Balance changes did not refresh affordability.");
        }
    }

    private static bool Selected(Component button) => ((GameObject)Get(button, "selectedObject")).activeSelf;
    private static void Credit(EctoplasmWallet wallet, double amount) =>
        typeof(EctoplasmWallet).GetMethod("CreditCollision", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(wallet, new object[] { amount });

    private static FieldInfo Field(object target, string name)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null) return field;
        }
        throw new MissingFieldException(target.GetType().Name, name);
    }

    private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
    private static object Get(object target, string name) => Field(target, name).GetValue(target);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Fixture : IDisposable
    {
        public readonly GameObject Root;
        public readonly SoulProgress Progress;
        public readonly Upgrades Upgrades;
        public readonly EctoplasmWallet Wallet;
        public readonly SoulsUIManager Souls;
        public readonly StatsProgressUIManager Stats;
        public readonly RadialUILayoutBuilder Generations;
        public readonly RadialUILayoutBuilder SoulBuilder;
        public readonly RadialUILayoutBuilder StatBuilder;
        public readonly SoulDetailedUI SoulInfo;
        public readonly SoulGenerationDetailedUI GenerationInfo;
        public readonly StatDetailedUI StatInfo;
        public readonly SoulData First;
        public readonly SoulData Second;
        public readonly SoulData Third;
        public readonly SoulData ThirdLocked;
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        public Fixture(int generation = 3)
        {
            Root = new GameObject("Radial UI checks") { hideFlags = HideFlags.HideAndDontSave };
            Root.SetActive(false);
            StatsProfile profile = Asset<StatsProfile>();
            Set(profile, "startGeneration", generation);
            Upgrades = Object("Upgrades").AddComponent<Upgrades>();
            Upgrades.Configure(profile);
            Wallet = Object("Wallet").AddComponent<EctoplasmWallet>();
            First = Soul("first", 1, 100f);
            Second = Soul("second", 2, 2f);
            Third = Soul("third", 3, 1f);
            ThirdLocked = Soul("third_locked", 3, 1f);
            Progress = Object("Progress").AddComponent<SoulProgress>();
            Set(Progress, "soulDataList", new[] { First, Second, Third, ThirdLocked, null, Third });
            Set(Progress, "startSoulDataId", First.Id);
            Progress.Configure(new HashSet<string> { Third.Id });

            Generations = Builder("Generations");
            SoulBuilder = Builder("Souls");
            StatBuilder = Builder("Stats");
            SoulInfo = Object("Soul info").AddComponent<SoulDetailedUI>();
            GenerationInfo = Object("Generation info").AddComponent<SoulGenerationDetailedUI>();
            StatInfo = Object("Stat info").AddComponent<StatDetailedUI>();
            SoulGenerationButton generationPrefab = Object("Generation prefab", true).AddComponent<SoulGenerationButton>();
            Set(generationPrefab, "selectedObject", Child(generationPrefab.transform, "Selected"));
            generationPrefab.gameObject.SetActive(false);
            SoulBuyButton soulPrefab = Object("Soul prefab", true).AddComponent<SoulBuyButton>();
            Set(soulPrefab, "selectedObject", Child(soulPrefab.transform, "Selected"));
            Set(soulPrefab, "controllingButton", soulPrefab.gameObject.AddComponent<Button>());
            soulPrefab.gameObject.SetActive(false);
            StatUpgradeButton statPrefab = Object("Stat prefab", true).AddComponent<StatUpgradeButton>();
            Set(statPrefab, "controllingButton", statPrefab.gameObject.AddComponent<Button>());
            statPrefab.gameObject.SetActive(false);
            StatDefinition definition = Asset<StatDefinition>();
            Set(definition, "statType", StatType.ChargeSpeed);
            Set(definition, "useUpgradeProgressRequirement", true);
            Set(definition, "upgradeProgressRequirementStep", 1);
            Set(definition, "stepMaxLevelPerGeneration", 1);

            Souls = Object("Soul manager").AddComponent<SoulsUIManager>();
            Set(Souls, "soulProgress", Progress);
            Set(Souls, "upgrades", Upgrades);
            Set(Souls, "ectoplasmWallet", Wallet);
            Set(Souls, "detailedUI", SoulInfo);
            Set(Souls, "generationDetailedUI", GenerationInfo);
            Set(Souls, "generationLayoutBuilder", Generations);
            Set(Souls, "soulLayoutBuilder", SoulBuilder);
            Set(Souls, "generationButtonPrefab", generationPrefab);
            Set(Souls, "soulButtonPrefab", soulPrefab);
            Stats = Object("Stats manager").AddComponent<StatsProgressUIManager>();
            Set(Stats, "upgrades", Upgrades);
            Set(Stats, "ectoplasmWallet", Wallet);
            Set(Stats, "detailedUI", StatInfo);
            Set(Stats, "layoutBuilder", StatBuilder);
            Set(Stats, "buttonPrefab", statPrefab);
            Set(Stats, "statDefinitions", new[] { definition });
            Root.SetActive(true);
        }

        private RadialUILayoutBuilder Builder(string name)
        {
            RadialUILayoutBuilder builder = Object(name, true).AddComponent<RadialUILayoutBuilder>();
            Set(builder, "placementDuration", 0f);
            Set(builder, "clearDuration", 0.25f);
            return builder;
        }

        private GameObject Object(string name, bool rect = false)
        {
            var result = rect ? new GameObject(name, typeof(RectTransform)) : new GameObject(name);
            result.transform.SetParent(Root.transform, false);
            return result;
        }

        private static GameObject Child(Transform parent, string name)
        {
            var result = new GameObject(name);
            result.transform.SetParent(parent, false);
            return result;
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            asset.hideFlags = HideFlags.HideAndDontSave;
            _assets.Add(asset);
            return asset;
        }

        private SoulData Soul(string id, int generation, float capacity)
        {
            SoulData data = Asset<SoulData>();
            Set(data, "id", id);
            Set(data, "localizedName", id);
            Set(data, "generation", generation);
            Set(data, "ectoCapacity", capacity);
            Set(data, "ectoplasmPrice", 100f);
            return data;
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(Root);
            foreach (ScriptableObject asset in _assets) UnityEngine.Object.DestroyImmediate(asset);
        }
    }
}
#endif

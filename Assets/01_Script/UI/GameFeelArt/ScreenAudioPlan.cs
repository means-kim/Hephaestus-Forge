#if UNITY_EDITOR
using System.Collections.Generic;

// 파일명과 슬롯을 명시한다. 폴더 정렬 순서나 새로 등록된 파일로 배치를 추론하지 않는다.
public static class ScreenAudioPlan
{
    private const string Prefab = "Assets/02_Prefab/";
    private const string Gold = "SFX/Economy/SE16_Gold";
    private const string Forge = Prefab + "GameFlow/ForgeMusic.prefab";
    private const string Title = Prefab + "GameFlow/Title.prefab";
    private const string Enhance = "Assets/07_Data/Enhance/EnhanceEffectCatalog.asset";
    private const string Shop = Prefab + "Shop/Shop.prefab";
    private const string Storage = Prefab + "Storage/Storage.prefab";
    private const string Pause = Prefab + "GameFlow/PauseRun.prefab";

    private static readonly string[] Music =
    {
        "MU02_01_Lyre", "MU02_02_Bass", "MU02_03_Pulse", "MU02_04_String",
        "MU02_05_Depth", "MU02_06_Variation", "MU03_01_Brass", "MU03_02_Choir"
    };

    public static IEnumerable<AudioBinding> Bindings
    {
        get
        {
            yield return new AudioBinding(Prefab + "Currency/CurrencyHud.prefab", typeof(CurrencyNoticeView),
                "_goldGainSound", Gold, source: true);

            // 겹침 조건이 미정인 보조음은 전용 필드만 채운다. 기본음 및 변형 슬롯은 유지한다.
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_strikeEdge", "SFX/Enhancement/SE01_L1_Edge");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_strikeAnvil", "SFX/Enhancement/SE01_L2_Anvil");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_strikeBody", "SFX/Enhancement/SE01_L3_Body");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_strikeOvertone", "SFX/Enhancement/SE01_L4_Overtone");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_strikeDivine", "SFX/Enhancement/SE01_L5_Divine");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_strikeFate", "SFX/Enhancement/SE01_L6_Fate");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_successBloom", "SFX/Enhancement/SE02_L1_Bloom");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_breakShards", "SFX/Enhancement/SE07_L1_Shards");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_breakRupture", "SFX/Enhancement/SE07_L2_Rupture");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_comboChain", "SFX/Combo/SE10_L1_Chain");
            yield return new AudioBinding(Enhance, typeof(EnhanceEffectCatalog), "_comboEnd", "SFX/Combo/SE11_ComboEnd");

            for (int i = 0; i < Music.Length; i++)
            {
                yield return new AudioBinding(Forge, typeof(ForgeMusicView),
                    "_layers", "BGM/Layers/" + Music[i], source: true, loop: true, index: i, length: ForgeMusicMix.LayerCount);
            }
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_fireLoop", "Ambience/AM01_FireLoop");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_ember", "Ambience/AM02_Ember");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_bellows", "Ambience/AM03_Bellows");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_lavaLoop", "Ambience/AM04_Lava");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_cool", "Ambience/AM05_Cool");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_chain", "Ambience/AM06_Chain");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_sanctumLoop", "Ambience/AM07_Sanctum");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_quench", "Ambience/AM08_Quench");
            yield return new AudioBinding(Forge, typeof(ForgeMusicView), "_upgrade", "SFX/Special/SE27_Upgrade");
            yield return new AudioBinding(Title, typeof(TitleButtonFeedback), "_hoverSound", "SFX/UI/SE12_04_Hover", count: 6);
            yield return new AudioBinding(Title, typeof(TitleButtonFeedback), "_wood", "SFX/UI/SE12_02_Wood", count: 6);
            yield return new AudioBinding(Title, typeof(TitleButtonFeedback), "_paper", "SFX/UI/SE12_03_Paper", count: 6);

            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_shopOpenSound", "SFX/Shop/SE14_05_Shop");
            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_buySound", "SFX/Shop/SE18_Buy");
            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_refreshSound", "SFX/Shop/SE19_Refresh");
            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_lockSound", "SFX/Shop/SE20_Lock");
            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_unlockSound", "SFX/Shop/SE20_02_Unlock");
            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_revealSound", "SFX/Shop/SE36_Reveal");
            yield return new AudioBinding(Shop, typeof(ShopEffectView), "_tripleSound", "SFX/Shop/SE36_03_Triple");

            yield return new AudioBinding(Storage, typeof(StorageSlotBarView), "_panelOpenSound", "SFX/Storage/SE14_Panel");
            yield return new AudioBinding(Storage, typeof(StorageSlotBarView), "_chestCloseSound", "SFX/Storage/SE14_01C_ChestClose");
            yield return new AudioBinding(Storage, typeof(StorageSlotBarView), "_storeSound", "SFX/Storage/SE33_Store");
            yield return new AudioBinding(Storage, typeof(StorageSlotBarView), "_returnSound", "SFX/Storage/SE34_Return");
            yield return new AudioBinding(Storage, typeof(StorageSlotBarView), "_glintSound", "SFX/Storage/SE35_Glint");

            yield return new AudioBinding(Pause, typeof(PauseRunView), "_denySound", "SFX/UI/SE13_Deny");
            yield return new AudioBinding(Pause, typeof(PauseRunView), "_settingsSound", "SFX/UI/SE14_02_Gear");
            yield return new AudioBinding(Pause, typeof(PauseRunView), "_pauseSound", "SFX/UI/SE14_03_Pause");
            yield return new AudioBinding(Pause, typeof(PauseRunView), "_confirmSound", "SFX/UI/SE14_04_Confirm");
        }
    }

    public static IEnumerable<AudioBinding> SceneBindings
    {
        get
        {
            yield return new AudioBinding("GameScene", typeof(SellEffectView), "_sound", Gold, source: true);
            yield return new AudioBinding("GameScene", typeof(GameFeelView), "_record", "SFX/Special/SE25_Reward");
            yield return new AudioBinding("GameScene", typeof(TitleButtonFeedback), "_metal", "SFX/UI/SE12_Click",
                source: true, count: 6);
            foreach (var binding in Bindings)
            {
                if (binding.Path.EndsWith(".prefab", System.StringComparison.Ordinal))
                {
                    yield return binding;
                }
            }
        }
    }
}
#endif

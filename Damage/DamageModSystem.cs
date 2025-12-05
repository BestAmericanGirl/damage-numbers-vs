using System;
using ConfigLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace DamageNumbers
{
	public class DamageModSystem : ModSystem
    {
		public DamageTextRenderer? DamageRenderer;
		public static DamageModSystem Instance;
		public static event Action SettingsChanged;
		public bool OverhaullibLoaded;

		private INetworkChannel channel;

		public override void Start(ICoreAPI api)
		{
			Instance = this;
			channel = api.Network.RegisterChannel("DamageText");
			channel.RegisterMessageType<DamagePacket>();

			try
			{
				DamageTextConfig.Instance = api.LoadModConfig<DamageTextConfig>(DamageTextConfig.ConfigName) ?? new DamageTextConfig();
				api.StoreModConfig(DamageTextConfig.Instance, DamageTextConfig.ConfigName);
			}
			catch (Exception) { DamageTextConfig.Instance = new DamageTextConfig(); }

			if (api.ModLoader.IsModEnabled("configlib"))
			{
				SubscribeToConfigChange(api);
			}

			OverhaullibLoaded = api.ModLoader.IsModEnabled("overhaullib");
		}
		public override void StartClientSide(ICoreClientAPI api)
        {
			DamageRenderer = new DamageTextRenderer(api);
			
			api.Event.RegisterRenderer(DamageRenderer, EnumRenderStage.Ortho);

			api.Network.GetChannel("DamageText").SetMessageHandler<DamagePacket>(OnDamagePacket);

			Mod.Logger.Notification("DamageNumbers: Client loaded.");
		}

        public override void StartServerSide(ICoreServerAPI api)
        {
			api.Event.OnEntitySpawn += DamageTextListener.AttachDamageTextListener;
			api.Event.OnEntityLoaded += DamageTextListener.AttachDamageTextListener;
		}

		private void OnDamagePacket(DamagePacket packet)
		{
			if (!DamageTextConfig.Instance.Enabled)
			{
				return;
			}

			if (!OverhaullibLoaded)
			{
				DamageRenderer?.SpawnDamageTextVanilla(packet);
				return;
			}

			DamageRenderer?.SpawnDamageText(packet);
		}
		private void SubscribeToConfigChange(ICoreAPI api)
		{
			ConfigLibModSystem system = api.ModLoader.GetModSystem<ConfigLibModSystem>();

			system.SettingChanged += (domain, config, setting) =>
			{
				if (domain != "damagenumbers") return;
				setting.AssignSettingValue(DamageTextConfig.Instance);
				SettingsChanged?.Invoke();
			};
			system.ConfigsLoaded += () =>
			{
				system.GetConfig("damagenumbers")?.AssignSettingsValues(DamageTextConfig.Instance);
			};
		}
	}
}

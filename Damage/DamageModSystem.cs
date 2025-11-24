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
		private INetworkChannel channel;
		public static event Action SettingsChanged;

		public override void Start(ICoreAPI api)
		{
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
		}
		public override void StartClientSide(ICoreClientAPI api)
        {
			Instance = this;
			DamageRenderer = new DamageTextRenderer(api);
			
			api.Event.RegisterRenderer(DamageRenderer, EnumRenderStage.Ortho);

			api.Network.GetChannel("DamageText").SetMessageHandler<DamagePacket>(OnDamagePacket);

			Mod.Logger.Notification("DamageNumbers: Client loaded.");
		}

        public override void StartServerSide(ICoreServerAPI api)
        {
			api.Event.OnEntitySpawn += DamageTextListener.AttachCOListener;
			api.Event.OnEntityLoaded += DamageTextListener.AttachCOListener;
		}

		private void OnDamagePacket(DamagePacket packet)
		{
			if (!DamageTextConfig.Instance.Enabled)
			{
				return;
			}

			DamageRenderer?.SpawnDamageText(packet.HitPos, packet.Damage, packet.DamageZone, packet.Collider);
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

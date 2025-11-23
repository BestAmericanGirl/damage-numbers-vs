using OpenTK.Mathematics;
using CombatOverhaul.Colliders;
using CombatOverhaul.DamageSystems;
using DamageNumbers;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace DamageNumbers
{
	public class DamageTextListener : EntityBehavior
	{
		DamageTextRenderer? renderer;

		public DamageTextListener(Entity entity) : base(entity)
		{
		}

		public override void AfterInitialized(bool onFirstSpawn)
		{
			if (entity.World.Side != EnumAppSide.Client)
			{
				var sdmgModel = entity.GetBehavior<EntityDamageModelBehavior>();
				if (sdmgModel != null)
				{
					sdmgModel.OnReceiveDamage += OnServerEntityDamage;
				}
				return;
			}
		}

		private void OnServerEntityDamage(ref float damage, DamageSource damageSource, ColliderTypes damageZone, string? collider)
		{
			Vec3d spawnPos;

			if (damageSource is ILocationalDamage locationalDamageSource)
			{
				spawnPos = new Vec3d(locationalDamageSource.Position.X, locationalDamageSource.Position.Y, locationalDamageSource.Position.Z);
			}
			else
			{
				spawnPos = entity.Pos.XYZ + new Vec3d(0, entity.CollisionBox.Y2 / 2, 0);
			}
				
			var packet = new DamagePacket
			{
				HitPos = spawnPos,
				Damage = damage,
				DamageZone = damageZone,
				Collider = collider ?? "",
			};

			IServerNetworkChannel channel = (IServerNetworkChannel)entity.World.Api.Network.GetChannel("DamageText");

			float maxDistance = 64f; // maximum distance to send damage numbers

			foreach (var player in entity.World.AllOnlinePlayers)
			{
				if (player.Entity == null) continue;

				double distanceSq = player.Entity.Pos.SquareDistanceTo(entity.Pos);
				if (distanceSq <= maxDistance * maxDistance)
				{
					channel.SendPacket(packet, (IServerPlayer)player);
				}
			}
			// channel.BroadcastPacket(packet);
		}

		public override string PropertyName() => "DamageTextListener";
	}
}

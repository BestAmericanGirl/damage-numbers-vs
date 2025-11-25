using CombatOverhaul.Colliders;
using CombatOverhaul.DamageSystems;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace DamageNumbers
{
	public class DamageTextListener
	{
		public static void AttachCOListener(Entity entity)
		{
			if (entity.World.Side == EnumAppSide.Client)
			{
				return;
			}
            var sdmgModel = entity.GetBehavior<EntityDamageModelBehavior>();

			if (sdmgModel != null)
			{
				sdmgModel.OnReceiveDamage += (ref float damage, DamageSource damageSource, ColliderTypes damageZone, string? collider) => {
					OnServerEntityDamage(entity, ref damage, damageSource, damageZone, collider);
                };

				return;
			}

			// Vanilla fallback for entities without a combat overhaul damage model
			var healthModel = entity.GetBehavior<EntityBehaviorHealth>();

			if (healthModel != null)
			{
				healthModel.onDamaged += (float damage, DamageSource damageSource) => {
					return OnServerEntityDamageVanilla(entity, damage, damageSource);
				};
			}
		}

		private static void OnServerEntityDamage(Entity entity, ref float damage, DamageSource damageSource, ColliderTypes damageZone, string? collider)
		{
			Vec3d spawnPos;

			if (damageSource is ILocationalDamage locationalDamageSource)
			{
				spawnPos = new Vec3d(locationalDamageSource.Position.X, locationalDamageSource.Position.Y, locationalDamageSource.Position.Z);
			}
			else
			{
				spawnPos = entity.Pos.XYZ + new Vec3d(0, entity.CollisionBox.Y2 * 3 / 4, 0);
			}

			EnumDamageType damageType = EnumDamageType.SlashingAttack;

			if (damageSource is ITypedDamage typedDamageSource)
			{
				damageType = typedDamageSource.DamageTypeData.DamageType;
			}
            else
			{
				damageType = damageSource.Type;
			}

				var packet = new DamagePacket
				{
					HitPos = spawnPos,
					Damage = damage,
					DamageZone = damageZone,
					Collider = collider ?? "",
					DamageType = damageType,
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
		}

		private static float OnServerEntityDamageVanilla(Entity entity, float damage, DamageSource damageSource)
		{
			OnServerEntityDamage(entity, ref damage, damageSource, ColliderTypes.Torso, "");
			return damage;
		}
	}
}

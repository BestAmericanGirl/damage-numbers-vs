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
		public static void AttachDamageTextListener(Entity entity)
		{
			if (entity.World.Side == EnumAppSide.Client)
			{
				return;
			}

			if (DamageModSystem.Instance.OverhaullibLoaded && AttachCOListener(entity))
			{
				return;
			}


			var healthModel = entity.GetBehavior<EntityBehaviorHealth>();

			if (healthModel == null)
			{
				return;
			}

			if (DamageModSystem.Instance.OverhaullibLoaded)
			{
				// Vanilla fallback for entities without a combat overhaul damage model
				healthModel.onDamaged += (float damage, DamageSource damageSource) => {
					return OnServerEntityDamageCOVanilla(entity, damage, damageSource);
				};
			}

			// True vanilla fallback when combat overhaul isn't loaded at all
			healthModel.onDamaged += (float damage, DamageSource damageSource) => {
				return OnServerEntityDamageVanilla(entity, damage, damageSource);
			};
		}

		private static bool AttachCOListener(Entity entity)
		{
			var sdmgModel = entity.GetBehavior<EntityDamageModelBehavior>();

			if (sdmgModel != null)
			{
				sdmgModel.OnReceiveDamage += (ref float damage, DamageSource damageSource, ColliderTypes damageZone, string? collider) => {
					OnServerEntityDamage(entity, ref damage, damageSource, damageZone, collider);
				};

				return true;
			}
			return false;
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
				spawnPos = DefaultEntityHitLocation(entity);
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
				DamageZone = (int)damageZone,
				Collider = collider ?? "",
				DamageType = damageType,
			};

			SendDamagePacket(entity, packet);
		}

		private static float OnServerEntityDamageCOVanilla(Entity entity, float damage, DamageSource damageSource)
		{
			OnServerEntityDamage(entity, ref damage, damageSource, ColliderTypes.Torso, "");
			return damage;
		}

		// No references to overhaullib, safe to jit in vanilla game
		private static float OnServerEntityDamageVanilla(Entity entity, float damage, DamageSource damageSource)
		{
			var spawnPos = DefaultEntityHitLocation(entity);
			if (damageSource.HitPosition != null)
			{
				spawnPos = damageSource.HitPosition.AddCopy(entity.Pos.XYZ);
			}

			var packet = new DamagePacket
			{
				HitPos = spawnPos,
				Damage = damage,
				DamageZone = 0,
				Collider = "",
				DamageType = damageSource.Type,
			};

			SendDamagePacket(entity, packet);

			return damage;
		}

		private static void SendDamagePacket(Entity entity, DamagePacket packet)
		{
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

		private static Vec3d DefaultEntityHitLocation(Entity entity)
		{
			return entity.Pos.XYZ + new Vec3d(0, entity.CollisionBox.Y2 * 3 / 4, 0);
		}
	}
}

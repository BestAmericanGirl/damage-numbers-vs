
using CombatOverhaul.Colliders;
using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace DamageNumbers
{
	[ProtoContract]
	public class DamagePacket
    {
		[ProtoMember(1)]
		public Vec3d HitPos = new Vec3d(0, 0, 0);

		[ProtoMember(2)]
		public float Damage;

		[ProtoMember(3)]
		public ColliderTypes DamageZone;

		[ProtoMember(4)]
		public string Collider = "";

		[ProtoMember(5)]
		public EnumDamageType DamageType;
	}
}

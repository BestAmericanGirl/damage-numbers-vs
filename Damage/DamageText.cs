using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Common;


namespace DamageNumbers
{
	public class DamageText
	{
		public LoadedTexture Tex;
		public string Text;
		public Vec3d WorldPos;
		public double StartMs;
		public float Opacity;
		public float UpOffset;
		public float Size;
		public CairoFont Font;
		public bool IsCrit = false;
		public float Damage = 0;
		public EnumDamageType DamageType;
	}
}

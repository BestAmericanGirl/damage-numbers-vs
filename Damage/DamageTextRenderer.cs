using System;
using System.Collections.Generic;
using System.Linq;
using CombatOverhaul.Colliders;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace DamageNumbers
{
	public class DamageTextRenderer : IRenderer
	{
		private const int iconSize = 256;
		ICoreClientAPI capi;
		List<DamageText> texts = new();

		CairoFont critFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.CritColorHex));

        private readonly Dictionary<EnumDamageType, LoadedTexture?> damageTypeToTexture = [];
		private Dictionary<EnumDamageType, double[]> damageTypeToRGBADoubles = [];
		LoadedTexture? critIcon;

		public DamageTextRenderer(ICoreClientAPI api)
		{
			capi = api;
			DamageModSystem.SettingsChanged += () =>
			{
				UpdateColors();
			};

			UpdateColors();
			LoadIconTextures();
		}

		public double RenderOrder => 0.4;
		public int RenderRange => 999999;

		public void SpawnDamageText(DamagePacket packet)
		{
			ColliderTypes damageZone = (ColliderTypes)packet.DamageZone;

			bool isCrit = damageZone == ColliderTypes.Critical || damageZone ==  ColliderTypes.Head;

			InternalSpawnDamageText(packet, isCrit);
		}

		public void SpawnDamageTextVanilla(DamagePacket packet)
		{
			// Vanilla doesn't have crits, but custom crit logic could go here
			// eg > some percent of max health && above a flat threshhold so you're not critting every bunny
			InternalSpawnDamageText(packet, false);
		}

		private void InternalSpawnDamageText(DamagePacket packet, bool isCrit)
		{
			Vec3d spawnPos = packet.HitPos;
			float damage = packet.Damage;
			EnumDamageType damageType = packet.DamageType;

			CairoFont font = getFont(isCrit, damageType);
			string text = ((float)Math.Round(damage, 2)).ToString() + (isCrit ? "!" : "");
			LoadedTexture textTexture = capi.Gui.TextTexture.GenTextTexture(text, font);

			float size = isCrit ? DamageTextConfig.Instance.FontSizeCrit : DamageTextConfig.Instance.FontSizeNormal;

			texts.Add(new DamageText()
			{
				WorldPos = spawnPos.Clone(),
				StartMs = capi.World.ElapsedMilliseconds,
				Text = text,
				Opacity = 1f,
				UpOffset = 0,
				Tex = textTexture,
				Size = size,
				Font = font,
				IsCrit = isCrit,
				Damage = damage,
				DamageType = damageType,
			});
		}

		public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
		{
			if (texts.Count == 0) return;

			double now = capi.World.ElapsedMilliseconds;

			for (int i = texts.Count - 1; i >= 0; i--)
			{
				var t = texts[i];
				double age = now - t.StartMs;

				// Lifespan
				if (age > DamageTextConfig.Instance.DurationInMs)
				{
					t.Tex?.Dispose();
					texts.RemoveAt(i);
					continue;
				}

				// Animation: float upward + fade
				t.UpOffset = (float)(age * DamageTextConfig.Instance.FloatSpeedUnitsPerSecond / 1000f);

				double fadeStart = DamageTextConfig.Instance.DurationInMs * 0.5;
				if (age <= fadeStart)
				{
					t.Opacity = 1f; // fully visible for the first half
				}
				else
				{
					double fadeProgress = (age - fadeStart) / (DamageTextConfig.Instance.DurationInMs - fadeStart);
					t.Opacity = 1f - (float)fadeProgress;
				}

				// Convert world position → screen position
				Vec3d screen = MatrixToolsd.Project(
					new Vec3d(t.WorldPos.X, t.WorldPos.Y + t.UpOffset, t.WorldPos.Z),
					capi.Render.PerspectiveProjectionMat,
					capi.Render.PerspectiveViewMat,
					capi.Render.FrameWidth,
					capi.Render.FrameHeight
				);

				if (screen.Z < 0) continue; // behind camera

				// Pop scaling
				float minScale = 2f;
				float maxScale = t.IsCrit ? DamageTextConfig.Instance.MaxPopScaleCrit : DamageTextConfig.Instance.MaxPopScaleNorm;
				float scale;

				float popDuration = DamageTextConfig.Instance.PopDurationInMs;
				float popScale = 1f;
				if (age < popDuration)
				{
					double progress = age / popDuration;
					popScale = minScale + (float)((maxScale - minScale) * progress);
				}
				else if (age < popDuration * 2)
				{
					double progress = (age - popDuration) / popDuration;
					popScale = maxScale - (float)((maxScale - minScale) * progress);
				}
				else
				{
					popScale = minScale;
				}

				// Apply distance scale but clamp
				float distanceScale = 1f / Math.Max(1f, (float)screen.Z);
				distanceScale = Math.Clamp(distanceScale, DamageTextConfig.Instance.MinDistanceScale, 1f); // never shrink below user configured scale

				// Damage scaling for big dopamine hit
				float damageScale = 1f + MathF.Log2(t.Damage + 1) * DamageTextConfig.Instance.DamageScale;

				// Combine all scales and apply to font size
				scale = popScale * distanceScale * damageScale;
				float size = t.Size * scale;

				float x = (float)screen.X;
				float y = capi.Render.FrameHeight - (float)screen.Y;

				t.Font.UnscaledFontsize = size;

				if (DamageTextConfig.Instance.StrokeEnabled)
				{
					t.Font.StrokeColor = HexToColor(DamageTextConfig.Instance.StrokeColorHex);
					t.Font.StrokeWidth = size / 10;
				}

				// Generate text texture
				capi.Gui.TextTexture.GenOrUpdateTextTexture(t.Text, t.Font, ref t.Tex);

				DrawText(t, x, y, size);
			}
		}

		public void Dispose()
		{
		}

		private CairoFont getFont(bool isCrit, EnumDamageType damageType)
		{
			if (isCrit)
			{
				return critFont;
			}

			return CairoFont.WhiteSmallText().WithColor(damageTypeToRGBADoubles.GetValueOrDefault(damageType, HexToColor(DamageTextConfig.Instance.NormalColorHex)));
		}

		private void LoadIconTextures()
		{
			LoadIconTexture(EnumDamageType.Gravity, "rock");
			LoadIconTexture(EnumDamageType.Fire, "fire");
			LoadIconTexture(EnumDamageType.BluntAttack, "hammer");
			LoadIconTexture(EnumDamageType.SlashingAttack, "swords");
			LoadIconTexture(EnumDamageType.PiercingAttack, "dagger");
			LoadIconTexture(EnumDamageType.Suffocation, "lungs");
			LoadIconTexture(EnumDamageType.Heal, "whiteheart");
			LoadIconTexture(EnumDamageType.Poison, "skull");
			LoadIconTexture(EnumDamageType.Hunger, "salad");
			LoadIconTexture(EnumDamageType.Crushing, "rock");
			LoadIconTexture(EnumDamageType.Frost, "snowflake");
			LoadIconTexture(EnumDamageType.Electricity, "lightning");
			LoadIconTexture(EnumDamageType.Heat, "hotsprings");
			LoadIconTexture(EnumDamageType.Injury, "heartbreak");
			LoadIconTexture(EnumDamageType.Acid, "acid");

			if (critIcon != null)
			{
				critIcon.Dispose();
			}

			critIcon = LoadSvg("collision", ColorUtil.WhiteArgbDouble);
		}

		private void LoadIconTexture(EnumDamageType damageType, string iconName)
		{
			if (damageTypeToTexture.ContainsKey(damageType))
			{
				damageTypeToTexture[damageType]?.Dispose();
			}
			damageTypeToTexture[damageType] = LoadSvg(iconName, damageTypeToRGBADoubles[damageType]);
		}

		private LoadedTexture? LoadSvg(string iconName, double[] rgbaDoubles)
		{
			AssetLocation textureLocation = new AssetLocation("damagenumbers", $"textures/{iconName}.svg");
			int color = ColorUtil.FromRGBADoubles(rgbaDoubles);
			color = ColorUtil.WhiteArgb;
			LoadedTexture texture = capi.Gui.LoadSvg(textureLocation, iconSize, iconSize, iconSize, iconSize, ColorUtil.WhiteArgb);
            if (texture == null)
            {
				DamageModSystem.Instance.Mod.Logger.Warning($"{textureLocation.ToString()} not found!");
            }

			return texture;
        }

		private void UpdateColors()
		{
			damageTypeToRGBADoubles = Enum.GetValues<EnumDamageType>()
				.ToDictionary(dt => dt, dt => HexToColor(DamageTextConfig.Instance.NormalColorHex));
			damageTypeToRGBADoubles[EnumDamageType.Heal] = HexToColor(DamageTextConfig.Instance.HealColorHex);

			damageTypeToRGBADoubles[EnumDamageType.Gravity] = HexToColor(DamageTextConfig.Instance.EnvColorHex);
			damageTypeToRGBADoubles[EnumDamageType.Crushing] = HexToColor(DamageTextConfig.Instance.EnvColorHex);
			damageTypeToRGBADoubles[EnumDamageType.Suffocation] = HexToColor(DamageTextConfig.Instance.EnvColorHex);

			damageTypeToRGBADoubles[EnumDamageType.Fire] = HexToColor(DamageTextConfig.Instance.HeatColorHex);
			damageTypeToRGBADoubles[EnumDamageType.Heat] = HexToColor(DamageTextConfig.Instance.HeatColorHex);

			damageTypeToRGBADoubles[EnumDamageType.Frost] = HexToColor(DamageTextConfig.Instance.FrostColorHex);
			damageTypeToRGBADoubles[EnumDamageType.Electricity] = HexToColor(DamageTextConfig.Instance.ElectricityColorHex);
			damageTypeToRGBADoubles[EnumDamageType.Hunger] = HexToColor(DamageTextConfig.Instance.HungerColorHex);
			damageTypeToRGBADoubles[EnumDamageType.Poison] = HexToColor(DamageTextConfig.Instance.PoisonDamageHex);


			critFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.CritColorHex));
		}

		private void DrawText(DamageText data, float x, float y, float size)
		{
			if (data.Opacity <= 0.01f)
				return;

			// Center anchor
			float tx = x - data.Tex.Width / 2f;
			float ty = y - data.Tex.Height / 2f;

			float a = data.Opacity;
			float shadowA = a * 0.5f;

			if (DamageTextConfig.Instance.IconsEnabled)
			{
				RenderIcon(data, tx, ty, a);
			}

			// Shadow
			capi.Render.Render2DTexturePremultipliedAlpha(
				data.Tex.TextureId,
				tx + 1, ty + 1,
				data.Tex.Width, data.Tex.Height,
				49,
				new Vec4f(shadowA, shadowA, shadowA, shadowA)
			);

			// Main text
			capi.Render.Render2DTexturePremultipliedAlpha(
				data.Tex.TextureId,
				tx, ty,
				data.Tex.Width, data.Tex.Height,
				51,
				new Vec4f(a, a, a, a)
			);
		}

		private void RenderIcon(DamageText data, float tx, float ty, float a)
		{
			LoadedTexture? iconTexture;
			iconTexture = damageTypeToTexture.GetValueOrDefault(data.DamageType);

			double[] rgba = damageTypeToRGBADoubles?.GetValueOrDefault(data.DamageType) ?? [0, 0, 0, 0];

			if (data.IsCrit)
			{
				iconTexture = critIcon;
				rgba = HexToColor(DamageTextConfig.Instance.CritColorHex);
			}

			if (iconTexture == null)
			{
				return;
			}

			Vec4f iconColor = new Vec4f((float)rgba[0], (float)rgba[1], (float)rgba[2], (float)a); // alpha = a

			// Decide icon size relative to text height
			int iconSize = (int)(data.Tex.Height * 0.5f); // half the text height, tweak if needed

			// Center the icon vertically on the text
			float iconX = tx - iconSize - 2; // small gap to the left of text
			float iconY = ty + (data.Tex.Height / 2f) - (iconSize / 1.6f);

			capi.Render.Render2DTexture(
				iconTexture.TextureId,
				iconX,
				iconY,
				iconSize,
				iconSize,
				48,
				iconColor
			);

		}

		static double[] HexToColor(string hex)
		{
			double[] res = ColorUtil.ToRGBADoubles(ColorUtil.Hex2Int(hex));
			res[3] = 1;
			return res;
		}
	}
}

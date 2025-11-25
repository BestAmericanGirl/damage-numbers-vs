using System;
using System.Collections.Generic;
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

		CairoFont normalFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.NormalColorHex));
		CairoFont critFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.CritColorHex));
		CairoFont healFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.HealColorHex));

		Dictionary<EnumDamageType, LoadedTexture?> damageTypeToTexture = [];
		LoadedTexture? critIcon;

		public DamageTextRenderer(ICoreClientAPI api)
		{
			capi = api;
			DamageModSystem.SettingsChanged += () =>
			{
				UpdateFonts();
			};

			LoadIconTextures();
		}

		public double RenderOrder => 0.4;
		public int RenderRange => 999999;

		public void SpawnDamageText(DamagePacket packet)
		{
			Vec3d spawnPos = packet.HitPos;
			float damage = packet.Damage;
			ColliderTypes damageZone = packet.DamageZone;
			EnumDamageType damageType = packet.DamageType;

			bool isCrit = damageZone == ColliderTypes.Critical || damageZone ==  ColliderTypes.Head;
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

			if (damageType == EnumDamageType.Heal)
			{
				return healFont;
			}

			return normalFont;
		}

		private void LoadIconTextures()
		{
			damageTypeToTexture[EnumDamageType.Gravity] = LoadSvg("rock", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Fire] = LoadSvg("fire", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.BluntAttack] = LoadSvg("hammer", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.SlashingAttack] = LoadSvg("swords", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.PiercingAttack] = LoadSvg("dagger", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Suffocation] = LoadSvg("lungs", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Heal] = LoadSvg("whiteheart", DamageTextConfig.Instance.HealColorHex);
			damageTypeToTexture[EnumDamageType.Poison] = LoadSvg("skull", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Hunger] = LoadSvg("salad", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Crushing] = LoadSvg("rock", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Frost] = LoadSvg("snowflake", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Electricity] = LoadSvg("lightning", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Heat] = LoadSvg("hotsprings", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Injury] = LoadSvg("heartbreak", DamageTextConfig.Instance.NormalColorHex);
			damageTypeToTexture[EnumDamageType.Acid] = LoadSvg("acid", DamageTextConfig.Instance.NormalColorHex);

			critIcon = LoadSvg("collision", DamageTextConfig.Instance.CritColorHex);
		}

		private LoadedTexture? LoadSvg(string iconName, string colorHex)
		{
			AssetLocation textureLocation = new AssetLocation("damagenumbers", $"textures/{iconName}.svg");
			LoadedTexture texture = capi.Gui.LoadSvg(textureLocation, iconSize, iconSize, iconSize, iconSize, ColorUtil.FromRGBADoubles(HexToColor(colorHex)));
            if (texture == null)
            {
				DamageModSystem.Instance.Mod.Logger.Warning($"{textureLocation.ToString()} not found!");
            }

			return texture;
        }

		private void UpdateFonts()
		{
			normalFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.NormalColorHex));
			critFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.CritColorHex));
			healFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.HealColorHex));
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

			if (data.IsCrit)
			{
				iconTexture = critIcon;
			}

			if (iconTexture == null)
			{
				return;
			}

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
				new Vec4f(a, a, a, a)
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

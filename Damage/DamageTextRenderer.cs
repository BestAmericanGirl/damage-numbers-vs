using System;
using System.Collections.Generic;
using CombatOverhaul.Colliders;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using static System.Net.Mime.MediaTypeNames;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace DamageNumbers
{
	public class DamageTextRenderer : IRenderer
	{
		ICoreClientAPI capi;
		List<DamageText> texts = new();

		CairoFont normalFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.NormalColorHex));
		CairoFont critFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.CritColorHex));

		public DamageTextRenderer(ICoreClientAPI api)
		{
			capi = api;
			DamageModSystem.SettingsChanged += () =>
			{
				UpdateFonts();
			};
		}

		public double RenderOrder => 0.4;
		public int RenderRange => 999999;

		public void SpawnDamageText(Vec3d spawnPos, float damage, ColliderTypes damageZone, string collider)
		{
			bool isCrit = damageZone == ColliderTypes.Critical || damageZone ==  ColliderTypes.Head;
			CairoFont font = isCrit ? critFont : normalFont;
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

		private void UpdateFonts()
		{
			normalFont = CairoFont.WhiteSmallText().WithColor(HexToColor(DamageTextConfig.Instance.NormalColorHex));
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

		static double[] HexToColor(string hex)
		{
			double[] res = ColorUtil.ToRGBADoubles(ColorUtil.Hex2Int(hex));
			res[3] = 1;
			return res;
		}
	}
}

namespace DamageNumbers
{
    public class DamageTextConfig
    {
		public static string ConfigName = "DamageNumbers.json";
		public static DamageTextConfig Instance = new();
		public bool Enabled = true;
		public float FontSizeNormal = 18;
		public float FontSizeCrit = 22;
		public float MinDistanceScale = 0.3f;
		public float MaxPopScaleNorm = 4f;
		public float MaxPopScaleCrit = 4f;
		public int DurationInMs = 1200;
		public int PopDurationInMs = 250;
		public string NormalColorHex = "#F06292";
		public string CritColorHex = "#E91E63";
		public string StrokeColorHex = "#000000";
		public string HealColorHex = "#33FFAA";
		public string EnvColorHex = "#888888";
		public string HeatColorHex = "#FF5722";
		public string FrostColorHex = "#90CAF9";
		public string ElectricityColorHex = "#FFF59D";
		public string HungerColorHex = "#795548";
		public string PoisonDamageHex = "#7E57C2";
		public bool StrokeEnabled = true;
		public float DamageScale = 0.5f;
		public float FloatSpeedUnitsPerSecond = 0.6f;
		public bool IconsEnabled = true;
	}
}

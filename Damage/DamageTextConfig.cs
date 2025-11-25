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
		public string NormalColorHex = "#F28F00";
		public string CritColorHex = "#FF3333";
		public string StrokeColorHex = "#000000";
		public string HealColorHex = "#33FFAA";
		public bool StrokeEnabled = true;
		public float DamageScale = 0.5f;
		public float FloatSpeedUnitsPerSecond = 0.6f;
		public bool IconsEnabled = true;
	}
}

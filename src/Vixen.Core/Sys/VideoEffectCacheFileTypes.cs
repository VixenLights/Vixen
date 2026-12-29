#nullable enable
namespace Vixen.Sys
{
	/// <summary>
	/// Image formats the Video effect can use for its cached frames, and the rule that maps any stored value to one of them.
	/// </summary>
	public static class VideoEffectCacheFileTypes
	{
		/// <summary>
		/// Bitmap frames. Fastest to write and read, largest on disk.
		/// </summary>
		public const string Bmp = "bmp";

		/// <summary>
		/// PNG frames. Smaller on disk, slightly slower to write and read.
		/// </summary>
		public const string Png = "png";

		/// <summary>
		/// The type used for new profiles and for blank or unsupported values.
		/// </summary>
		public const string Default = Bmp;

		/// <summary>
		/// Gets the supported cache file types in display order.
		/// </summary>
		public static IReadOnlyList<string> Supported { get; } = [Bmp, Png];

		/// <summary>
		/// Determines whether a value names a supported cache file type.
		/// </summary>
		/// <param name="value">The value to test. Case, surrounding white space, and one leading dot are ignored.</param>
		/// <returns><c>true</c> if the value names a supported type; otherwise, <c>false</c>.</returns>
		public static bool IsSupported(string? value)
		{
			return TryCanonicalize(value) != null;
		}

		/// <summary>
		/// Returns the supported cache file type named by a value, or <see cref="Default"/> when the value is null, blank, or unsupported.
		/// </summary>
		/// <param name="value">The value to normalize. Case, surrounding white space, and one leading dot are ignored.</param>
		/// <returns>A lower-case supported cache file type; never <c>null</c>.</returns>
		public static string Normalize(string? value)
		{
			return TryCanonicalize(value) ?? Default;
		}

		private static string? TryCanonicalize(string? value)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return null;
			}

			var candidate = value.Trim().TrimStart('.').ToLowerInvariant();
			return Supported.Contains(candidate) ? candidate : null;
		}
	}
}

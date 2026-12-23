#nullable enable

using System.ComponentModel;
using Common.WPFCommon.PropertyGrid;
using Vixen.Module.Effect;
using Vixen.TypeConverters;

namespace VixenModules.Editor.EffectEditor.Internal
{
	/// <summary>
	/// Merges the same-named property of several effects so the effect editor can edit them together.
	/// </summary>
	/// <remarks>
	/// Unlike the base class, a mixed selection shows the first effect's value, except for drop-down style properties
	/// that must be chosen again to change. Collection properties show the first effect's collection, and each effect
	/// is marked dirty when its collection is replaced.
	/// </remarks>
	internal sealed class EffectMergedPropertyDescriptor : MergedPropertyDescriptor
	{
		/// <summary>
		/// Initializes a new instance of the <see cref="EffectMergedPropertyDescriptor"/> class.
		/// </summary>
		/// <param name="descriptors">The descriptors of the merged property, one for each selected effect, in selection order.</param>
		public EffectMergedPropertyDescriptor(PropertyDescriptor[] descriptors)
			: base(descriptors)
		{
		}

		/// <inheritdoc/>
		protected override bool ReturnsMergedCollection => false;

		/// <inheritdoc/>
		/// <returns>
		/// <see langword="null"/> for an enumeration or target element depth, so the user must make a selection to change
		/// it; otherwise, <paramref name="firstValue"/>.
		/// </returns>
		protected override object? GetMixedValue(object? firstValue)
		{
			if (Converter is TargetElementDepthConverter || firstValue is Enum)
			{
				return null;
			}

			return firstValue;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Effect collection types cannot report changes to their contents up to the effect, so the effect is marked
		/// dirty here to make it render again.
		/// </remarks>
		protected override void OnCollectionValueSet(object? component)
		{
			if (component is IEffectModuleInstance instance)
			{
				instance.MarkDirty();
			}
		}
	}
}

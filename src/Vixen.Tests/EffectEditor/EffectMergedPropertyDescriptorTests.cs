using System.ComponentModel;
using VixenModules.Editor.EffectEditor;
using VixenModules.Editor.EffectEditor.Internal;
using Xunit;

namespace Vixen.Tests.EffectEditor;

public class EffectMergedPropertyDescriptorTests
{
	[Fact]
	public void GetValue_ValuesDiffer_ReturnsFirstValue()
	{
		// Arrange
		var targets = new[] { new Host { Text = "a" }, new Host { Text = "b" } };
		var merged = CreateDescriptor(targets, nameof(Host.Text));

		// Act
		var result = merged.GetValue(targets, out var allEqual);

		// Assert
		Assert.False(allEqual);
		Assert.Equal("a", result);
	}

	[Fact]
	public void GetValue_EnumValuesDiffer_ReturnsNull()
	{
		// Arrange
		var targets = new[] { new Host { Mode = DayOfWeek.Monday }, new Host { Mode = DayOfWeek.Friday } };
		var merged = CreateDescriptor(targets, nameof(Host.Mode));

		// Act
		var result = merged.GetValue(targets, out var allEqual);

		// Assert
		Assert.False(allEqual);
		Assert.Null(result);
	}

	[Fact]
	public void GetValue_EqualCollections_ReturnsFirstComponentsCollection()
	{
		// Arrange
		var targets = new[] { new Host { Items = [1, 2] }, new Host { Items = [1, 2] } };
		var merged = CreateDescriptor(targets, nameof(Host.Items));

		// Act
		var result = merged.GetValue(targets, out var allEqual);

		// Assert
		Assert.True(allEqual);
		Assert.Same(targets[0].Items, result);
	}

	[Fact]
	public void GetMergedProperties_CreatesEffectMergedDescriptorForEachCommonProperty()
	{
		// Arrange
		var targets = new object[] { new Host(), new Host() };

		// Act
		var merged = ObjectServices.GetMergedProperties(targets).ToList();

		// Assert
		string[] expected = [nameof(Host.Items), nameof(Host.Mode), nameof(Host.Text)];
		Assert.Equal(expected, merged.Select(d => d.Name).Order());
		Assert.All(merged, d => Assert.IsType<EffectMergedPropertyDescriptor>(d));
	}

	private static EffectMergedPropertyDescriptor CreateDescriptor(Host[] targets, string propertyName)
	{
		var descriptors = targets.Select(t => TypeDescriptor.GetProperties(t)[propertyName]!).ToArray();
		return new EffectMergedPropertyDescriptor(descriptors);
	}

	public class Host
	{
		public string? Text { get; set; }

		public DayOfWeek Mode { get; set; }

		public List<int> Items { get; set; } = [];
	}
}

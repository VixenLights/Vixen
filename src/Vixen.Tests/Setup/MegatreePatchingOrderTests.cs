using System.Collections;
using System.Reflection;
using Xunit;
using VixenApplication.Setup.ElementTemplates;
using Vixen.Tests.Core;
using Vixen.Services;
using Vixen.Sys;
using Vixen.Sys.Managers;
using VixenModules.Property.Order;

namespace Vixen.Tests.Setup;

/// <summary>
/// Verifies the patching order generated for pixel Megatrees.
/// </summary>
[Collection(OutputControllerOutputIndexTestCollection.Name)]
public sealed class MegatreePatchingOrderTests
{
	/// <summary>
	/// Verifies Bottom Right starts at the bottom of the rightmost string without Zig Zag.
	/// </summary>
	[StaFact]
	public async Task BottomRightWithoutZigZag_StartsAtBottomOfRightmostString()
	{
		var actual = await GeneratePatchingOrder("BottomRight", zigZag: false);

		Assert.Equal(
			["String 5 Pixel 1", "String 5 Pixel 2", "String 5 Pixel 3", "String 5 Pixel 4", "String 5 Pixel 5",
				"String 4 Pixel 1", "String 4 Pixel 2", "String 4 Pixel 3", "String 4 Pixel 4", "String 4 Pixel 5",
				"String 3 Pixel 1", "String 3 Pixel 2", "String 3 Pixel 3", "String 3 Pixel 4", "String 3 Pixel 5",
				"String 2 Pixel 1", "String 2 Pixel 2", "String 2 Pixel 3", "String 2 Pixel 4", "String 2 Pixel 5",
				"String 1 Pixel 1", "String 1 Pixel 2", "String 1 Pixel 3", "String 1 Pixel 4", "String 1 Pixel 5"],
			actual);
	}

	/// <summary>
	/// Verifies Bottom Right alternates each string after selecting the rightmost string without Zig Zag.
	/// </summary>
	[StaFact]
	public async Task BottomRightWithZigZag_AlternatesStringsFromRightToLeft()
	{
		var actual = await GeneratePatchingOrder("BottomRight", zigZag: true);

		Assert.Equal(
			["String 5 Pixel 1", "String 5 Pixel 2", "String 5 Pixel 3", "String 5 Pixel 4", "String 5 Pixel 5",
				"String 4 Pixel 5", "String 4 Pixel 4", "String 4 Pixel 3", "String 4 Pixel 2", "String 4 Pixel 1",
				"String 3 Pixel 1", "String 3 Pixel 2", "String 3 Pixel 3", "String 3 Pixel 4", "String 3 Pixel 5",
				"String 2 Pixel 5", "String 2 Pixel 4", "String 2 Pixel 3", "String 2 Pixel 2", "String 2 Pixel 1",
				"String 1 Pixel 1", "String 1 Pixel 2", "String 1 Pixel 3", "String 1 Pixel 4", "String 1 Pixel 5"],
			actual);
	}

	/// <summary>
	/// Verifies Bottom Left retains left-to-right order while Zig Zag alternates each string.
	/// </summary>
	[StaFact]
	public async Task BottomLeftWithZigZag_RetainsLeftToRightStringOrder()
	{
		var actual = await GeneratePatchingOrder("BottomLeft", zigZag: true);

		Assert.Equal(
			["String 1 Pixel 1", "String 1 Pixel 2", "String 1 Pixel 3", "String 1 Pixel 4", "String 1 Pixel 5",
				"String 2 Pixel 5", "String 2 Pixel 4", "String 2 Pixel 3", "String 2 Pixel 2", "String 2 Pixel 1",
				"String 3 Pixel 1", "String 3 Pixel 2", "String 3 Pixel 3", "String 3 Pixel 4", "String 3 Pixel 5",
				"String 4 Pixel 5", "String 4 Pixel 4", "String 4 Pixel 3", "String 4 Pixel 2", "String 4 Pixel 1",
				"String 5 Pixel 1", "String 5 Pixel 2", "String 5 Pixel 3", "String 5 Pixel 4", "String 5 Pixel 5"],
			actual);
	}

	private static async Task<string[]> GeneratePatchingOrder(string startLocation, bool zigZag)
	{
		using var system = new TestSystem();
		using var template = new Megatree();
		SetField(template, "_treeName", "Megatree Patching Order Test");
		SetField(template, "_stringCount", 5);
		SetField(template, "_pixelTree", true);
		SetField(template, "_pixelsPerString", 5);
		SetField(template, "_zigZag", zigZag);
		SetField(template, "_zigZagEvery", 5);
		SetEnumField(template, "_startLocation", startLocation);
		SetTextField(template, "textBoxStringPrefix", "String ");
		SetTextField(template, "textBoxPixelPrefix", "Pixel ");

		var result = await template.GenerateElements();
		var root = result.First();
		var getLeaves = root.GetType().GetMethod("GetLeafEnumerator", BindingFlags.Instance | BindingFlags.Public);
		Assert.NotNull(getLeaves);
		var leaves = ((IEnumerable)getLeaves!.Invoke(root, null)!).Cast<object>().ToArray();

		return leaves
			.Select((leaf, index) => new
			{
				Name = GetPixelName(leaf),
				Order = GetPatchingOrder(leaf),
				Index = index
			})
			.OrderBy(leaf => leaf.Order)
			.ThenBy(leaf => leaf.Index)
			.Select(leaf => leaf.Name)
			.ToArray();
	}

	private sealed class TestSystem : IDisposable
	{
		private readonly Dictionary<PropertyInfo, object?> _previous = new();

		public TestSystem()
		{
			if (ApplicationServices.GetModuleDescriptor(OrderDescriptor.ModuleId) == null)
			{
				Modules.LoadModule(typeof(OrderDescriptor).Assembly.Location);
			}

			Set(nameof(VixenSystem.Instrumentation), new Vixen.Sys.Instrumentation.Instrumentation());
			Set(nameof(VixenSystem.DataFlow), new DataFlowManager());
			Set(nameof(VixenSystem.Elements), new ElementManager());
			Set(nameof(VixenSystem.Nodes), new NodeManager());
			Set(nameof(VixenSystem.ModuleStore), new ModuleStore());
		}

		private void Set(string name, object value)
		{
			var property = typeof(VixenSystem).GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!;
			_previous.Add(property, property.GetValue(null));
			property.SetValue(null, value);
		}

		public void Dispose()
		{
			foreach (var (property, value) in _previous)
			{
				property.SetValue(null, value);
			}
		}
	}

	private static string GetPixelName(object node)
	{
		var name = GetProperty<string>(node, "Name");
		var stringMarker = name.LastIndexOf(" String ", StringComparison.Ordinal);
		Assert.True(stringMarker >= 0);
		return name[(stringMarker + 1)..];
	}

	private static int GetPatchingOrder(object node)
	{
		var propertyManager = node.GetType().GetProperty("Properties", BindingFlags.Instance | BindingFlags.Public)?.GetValue(node);
		Assert.NotNull(propertyManager);
		var properties = Assert.IsAssignableFrom<IEnumerable>(propertyManager);
		foreach (var property in properties)
		{
			if (!property.GetType().Name.Contains("Order", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}

			var order = property.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
				.FirstOrDefault(candidate =>
					candidate.Name.Contains("Order", StringComparison.OrdinalIgnoreCase) &&
					candidate.PropertyType == typeof(int));
			if (order is not null)
			{
				return (int)order.GetValue(property)!;
			}
		}

		throw new Xunit.Sdk.XunitException($"No patching order property was found on {node.GetType().FullName}.");
	}

	private static void SetField(object instance, string fieldName, object value)
	{
		var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.NotNull(field);
		field!.SetValue(instance, value);
	}

	private static void SetEnumField(object instance, string fieldName, string value)
	{
		var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.NotNull(field);
		field!.SetValue(instance, Enum.Parse(field.FieldType, value));
	}

	private static void SetTextField(object instance, string fieldName, string value)
	{
		var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.NotNull(field);
		var control = field!.GetValue(instance);
		Assert.NotNull(control);
		var text = control!.GetType().GetProperty("Text", BindingFlags.Instance | BindingFlags.Public);
		Assert.NotNull(text);
		text!.SetValue(control, value);
	}

	private static T GetProperty<T>(object instance, string propertyName)
	{
		var property = instance.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
		Assert.NotNull(property);
		return Assert.IsType<T>(property!.GetValue(instance));
	}
}

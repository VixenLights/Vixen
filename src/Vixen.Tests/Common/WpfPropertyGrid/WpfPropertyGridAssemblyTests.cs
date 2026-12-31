using System.Collections;
using System.Reflection;
using System.Resources;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.WpfPropertyGrid.Controls;
using System.Windows.Controls.WpfPropertyGrid.Themes;
using System.Windows.Media;
using Xunit;
using WpfApplication = System.Windows.Application;

namespace Vixen.Tests.Common.WpfPropertyGrid;

public class WpfPropertyGridAssemblyTests
{
	// Do not go back to the names with this prefix. Earlier releases installed those files with
	// version 2010.11.10, and an upgrade drops a file whose version is lower (VIX-4082).
	private const string OldNamePrefix = "System.Windows.Controls.";

	public static TheoryData<string> AssemblyNames => ["WpfPropertyGrid", "WpfPropertyGrid.Themes"];

	[Theory]
	[MemberData(nameof(AssemblyNames))]
	public void AssemblyVersion_MatchesVixenCore(string assemblyName)
	{
		Assert.Equal(Assembly.Load("Vixen.Core").GetName().Version, Assembly.Load(assemblyName).GetName().Version);
	}

	[Theory]
	[MemberData(nameof(AssemblyNames))]
	public void CompiledXaml_DoesNotUseOldAssemblyNameInResourcePaths(string assemblyName)
	{
		var resources = ReadCompiledXaml(assemblyName);

		Assert.NotEmpty(resources);
		Assert.All(resources, r => Assert.DoesNotContain($"{OldNamePrefix}{assemblyName};component", r.Value));
	}

	[StaTheory]
	[MemberData(nameof(AssemblyNames))]
	public void CompiledXaml_AllResourceDictionariesLoad(string assemblyName)
	{
		foreach (var name in ReadCompiledXaml(assemblyName).Keys)
		{
			var uri = new Uri($"/{assemblyName};component/{Path.ChangeExtension(name, ".xaml")}", UriKind.Relative);

			Assert.IsType<ResourceDictionary>(WpfApplication.LoadComponent(uri), exactMatch: false);
		}
	}

	[StaFact]
	public void KaxamlTheme_LoadsItsResources()
	{
		var theme = new KaxamlTheme();

		Assert.True(theme.Count + theme.MergedDictionaries.Count > 0);
	}

	[StaFact]
	public void SearchTextBox_TemplateLoadsItsImages()
	{
		// Arrange
		var searchBox = new SearchTextBox();
		searchBox.Resources.MergedDictionaries.Add((ResourceDictionary)WpfApplication.LoadComponent(
			new Uri("/WpfPropertyGrid;component/Themes/Generic.xaml", UriKind.Relative)));

		// Act
		searchBox.ApplyTemplate();
		searchBox.Measure(new Size(200, 30));

		// Assert
		var images = Descendants(searchBox).OfType<Image>().ToList();
		Assert.NotEmpty(images);
		Assert.All(images, i => Assert.True(i.Source is { Width: > 0 }));
	}

	private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
	{
		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			var child = VisualTreeHelper.GetChild(parent, i);
			yield return child;
			foreach (var descendant in Descendants(child))
			{
				yield return descendant;
			}
		}
	}

	private static Dictionary<string, string> ReadCompiledXaml(string assemblyName)
	{
		var assembly = Assembly.Load(assemblyName);
		using var stream = assembly.GetManifestResourceStream($"{assemblyName}.g.resources");
		Assert.NotNull(stream);
		using var reader = new ResourceReader(stream);
		var result = new Dictionary<string, string>();
		foreach (DictionaryEntry entry in reader)
		{
			if (entry.Key is string name && name.EndsWith(".baml", StringComparison.Ordinal) && entry.Value is Stream content)
			{
				using var text = new StreamReader(content, Encoding.UTF8);
				result.Add(name, text.ReadToEnd());
			}
		}
		return result;
	}
}

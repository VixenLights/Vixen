using System.ComponentModel;
using System.Runtime.Serialization;
using Common.WPFCommon.PropertyGrid;
using Xunit;

namespace Vixen.Tests.Common.WPFCommon;

public class MergedPropertyDescriptorTests
{
	[Fact]
	public void SetValue_SerializableType_GivesEachComponentItsOwnCopy()
	{
		// Arrange
		var targets = new[] { new Host(), new Host() };
		var merged = CreateDescriptor(targets, nameof(Host.Serializable));
		var value = new SerializablePayload { Name = "a", Values = [1, 2, 3] };

		// Act
		merged.SetValue(targets, value);

		// Assert
		Assert.NotSame(value, targets[0].Serializable);
		Assert.NotSame(targets[0].Serializable, targets[1].Serializable);
		Assert.All(targets, t =>
		{
			Assert.Equal("a", t.Serializable!.Name);
			Assert.Equal([1, 2, 3], t.Serializable.Values);
		});
	}

	[Fact]
	public void SetValue_DataContractType_CopiesDataMembersOnly()
	{
		// Arrange
		var targets = new[] { new Host(), new Host() };
		var merged = CreateDescriptor(targets, nameof(Host.DataContract));
		var value = new DataContractPayload { Kept = "kept", Dropped = "dropped" };

		// Act
		merged.SetValue(targets, value);

		// Assert
		Assert.NotSame(targets[0].DataContract, targets[1].DataContract);
		Assert.All(targets, t =>
		{
			Assert.Equal("kept", t.DataContract!.Kept);
			Assert.Null(t.DataContract.Dropped);
		});
	}

	[Fact]
	public void SetValue_TypeThatCannotBeCopied_SharesTheInstance()
	{
		// Arrange
		var targets = new[] { new Host(), new Host() };
		var merged = CreateDescriptor(targets, nameof(Host.Uncopyable));
		var value = new UncopyablePayload(5);

		// Act
		merged.SetValue(targets, value);

		// Assert
		Assert.Same(value, targets[0].Uncopyable);
		Assert.Same(value, targets[1].Uncopyable);
	}

	[Fact]
	public void GetValue_ValuesDiffer_ReturnsNull()
	{
		// Arrange
		var targets = new[] { new Host { Text = "a" }, new Host { Text = "b" } };
		var merged = CreateDescriptor(targets, nameof(Host.Text));

		// Act
		var result = merged.GetValue(targets, out var allEqual);

		// Assert
		Assert.False(allEqual);
		Assert.Null(result);
	}

	[Fact]
	public void GetValue_EqualCollections_ReturnsMergedCollection()
	{
		// Arrange
		var targets = new[] { new Host { Items = [1, 2] }, new Host { Items = [1, 2] } };
		var merged = CreateDescriptor(targets, nameof(Host.Items));

		// Act
		var result = merged.GetValue(targets, out var allEqual);

		// Assert
		Assert.True(allEqual);
		Assert.NotSame(targets[0].Items, result);
		Assert.Equal([1, 2], ((System.Collections.ICollection)result!).Cast<int>());
	}

	[Fact]
	public void RemoveValueChanged_StopsNotifications()
	{
		// Arrange
		var targets = new[] { new Host(), new Host() };
		var merged = CreateDescriptor(targets, nameof(Host.Text));
		var calls = 0;
		EventHandler handler = (_, _) => calls++;
		merged.AddValueChanged(targets, handler);
		merged.RemoveValueChanged(targets, handler);

		// Act
		merged.SetValue(targets, "changed");

		// Assert
		Assert.Equal(0, calls);
	}

	private static MergedPropertyDescriptor CreateDescriptor(Host[] targets, string propertyName)
	{
		var descriptors = targets.Select(t => TypeDescriptor.GetProperties(t)[propertyName]!).ToArray();
		return new MergedPropertyDescriptor(descriptors);
	}

	public class Host
	{
		public string? Text { get; set; }

		public List<int> Items { get; set; } = [];

		public SerializablePayload? Serializable { get; set; }

		public DataContractPayload? DataContract { get; set; }

		public UncopyablePayload? Uncopyable { get; set; }
	}

	[Serializable]
	public class SerializablePayload
	{
		public string? Name { get; set; }

		public List<int> Values { get; set; } = [];
	}

	[DataContract]
	public class DataContractPayload
	{
		[DataMember]
		public string? Kept { get; set; }

		public string? Dropped { get; set; }
	}

	public class UncopyablePayload(int value)
	{
		public int Value { get; } = value;
	}
}

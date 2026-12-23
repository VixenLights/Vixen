/*
 * Copyright © 2010, Denys Vuika
 * Modifications Copyright © 2026 Vixen Team
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *  http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 *
 * Modified by the Vixen Team: merged the separate WpfPropertyGrid and
 * EffectEditor copies into WPFCommon and replaced the BinaryFormatter and
 * MessagePack value copies with DataContractSerializer.
 */

#nullable enable

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using NLog;

namespace Common.WPFCommon.PropertyGrid
{
	/// <summary>
	/// Presents the same-named property of several objects as a single property so a property grid can edit them together.
	/// </summary>
	/// <remarks>
	/// The component passed to every member is an <see cref="Array"/> of the selected objects, in the same order as the
	/// descriptors given to the constructor. Derived classes customize how differing values are shown and react to
	/// collection updates through the protected virtual members.
	/// </remarks>
	[DebuggerDisplay("{Name}")]
	public class MergedPropertyDescriptor : PropertyDescriptor
	{
		private static readonly Logger Logging = LogManager.GetCurrentClassLogger();

		private readonly PropertyDescriptor[] _descriptors;
		private TriState _canReset;
		private MultiMergeCollection? _collection;
		private TriState _localizable;
		private TriState _readOnly;
		private TriState _browsable;
		private Hashtable? _handlers;
		private bool _internalValueSet;

		/// <summary>
		/// Initializes a new instance of the <see cref="MergedPropertyDescriptor"/> class.
		/// </summary>
		/// <param name="descriptors">The descriptors of the merged property, one for each selected object, in selection order.</param>
		public MergedPropertyDescriptor(PropertyDescriptor[] descriptors)
			: base(descriptors[0].Name, null)
		{
			_descriptors = descriptors;
		}

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException"><paramref name="component"/> or <paramref name="handler"/> is <see langword="null"/>.</exception>
		/// <exception cref="ArgumentException"><paramref name="component"/> is not an <see cref="Array"/>.</exception>
		public sealed override void AddValueChanged(object component, EventHandler handler)
		{
			ArgumentNullException.ThrowIfNull(component);
			ArgumentNullException.ThrowIfNull(handler);

			if (component is not Array targets) throw new ArgumentException("Descriptor expects an array of objects!");

			_handlers ??= new Hashtable();

			for (int i = 0; i < _descriptors.Length; i++)
			{
				object? target = targets.GetValue(i);

				_descriptors[i].AddValueChanged(target!, OnValueChanged);
				EventHandler? h = (EventHandler?)_handlers[target!];
				_handlers[target!] = Delegate.Combine(h, handler);
			}
		}

		/// <inheritdoc/>
		/// <exception cref="ArgumentNullException"><paramref name="component"/> or <paramref name="handler"/> is <see langword="null"/>.</exception>
		/// <exception cref="ArgumentException"><paramref name="component"/> is not an <see cref="Array"/>.</exception>
		public sealed override void RemoveValueChanged(object component, EventHandler handler)
		{
			ArgumentNullException.ThrowIfNull(component);
			ArgumentNullException.ThrowIfNull(handler);

			if (component is not Array targets) throw new ArgumentException("Descriptor expects an array of objects!");

			for (int i = 0; i < _descriptors.Length; i++)
			{
				object? target = targets.GetValue(i);

				_descriptors[i].RemoveValueChanged(target!, OnValueChanged);
				if (_handlers != null)
				{
					EventHandler? h = (EventHandler?)_handlers[target!];
					h = (EventHandler?)Delegate.Remove(h, handler);

					if (h != null)
						_handlers[target!] = h;
					else
						_handlers.Remove(target!);
				}
			}
		}

		/// <inheritdoc/>
		protected override void OnValueChanged(object? component, EventArgs e)
		{
			if (_internalValueSet) return;

			if (component != null && _handlers != null)
			{
				EventHandler? handler = (EventHandler?)_handlers[component];
				handler?.Invoke(component, e);
			}
		}

		/// <inheritdoc/>
		public override bool CanResetValue(object component)
		{
			if (_canReset == TriState.Unknown)
			{
				_canReset = TriState.Yes;
				Array a = (Array)component;
				for (int i = 0; i < _descriptors.Length; i++)
				{
					if (!_descriptors[i].CanResetValue(GetPropertyOwnerForComponent(a, i)))
					{
						_canReset = TriState.No;
						break;
					}
				}
			}
			return _canReset == TriState.Yes;
		}

		/// <inheritdoc/>
		protected override AttributeCollection CreateAttributeCollection()
		{
			IEnumerable<Attribute>? attributes = null;

			foreach (PropertyDescriptor descriptor in _descriptors)
			{
				var buffer = new Attribute[descriptor.Attributes.Count];
				descriptor.Attributes.CopyTo(buffer, 0);
				attributes = attributes == null ? buffer : attributes.Intersect(buffer);
			}

			return new AttributeCollection(attributes!.ToArray());
		}

		/// <inheritdoc/>
		public override object? GetEditor(Type editorBaseType)
		{
			return _descriptors[0].GetEditor(editorBaseType);
		}

		/// <inheritdoc/>
		public override object? GetValue(object? component)
		{
			return GetValue((Array)component!, out _);
		}

		/// <summary>
		/// Gets the merged value of the property across the selected objects.
		/// </summary>
		/// <param name="components">The selected objects, in the same order as the descriptors.</param>
		/// <param name="allEqual">When this method returns, contains <see langword="true"/> if every selected object has the same value; otherwise, <see langword="false"/>. This parameter is treated as uninitialized.</param>
		/// <returns>
		/// The shared value when every object has the same value; otherwise, the value chosen by <see cref="GetMixedValue"/>.
		/// For a collection property whose collections are equal and not empty, the value chosen by <see cref="ReturnsMergedCollection"/>.
		/// </returns>
		public object? GetValue(Array components, out bool allEqual)
		{
			allEqual = true;
			object? firstValue = _descriptors[0].GetValue(GetPropertyOwnerForComponent(components, 0));
			if (firstValue is ICollection firstCollection)
			{
				if (_collection == null)
					_collection = new MultiMergeCollection(firstCollection);
				else
				{
					if (_collection.Locked)
						return _collection;

					_collection.SetItems(firstCollection);
				}
			}
			for (int i = 1; i < _descriptors.Length; i++)
			{
				object? value = _descriptors[i].GetValue(GetPropertyOwnerForComponent(components, i));
				if (_collection != null)
				{
					if (!_collection.MergeCollection((ICollection)value!))
					{
						allEqual = false;
						return GetMixedValue(firstValue);
					}
				}
				else if ((firstValue != null || value != null) && (firstValue == null || !firstValue.Equals(value)))
				{
					allEqual = false;
					return GetMixedValue(firstValue);
				}
			}

			if (_collection != null && _collection.Count == 0)
				return null;

			if (_collection != null && ReturnsMergedCollection)
				return _collection;

			return firstValue;
		}

		/// <summary>
		/// Gets the value of the property for each selected object.
		/// </summary>
		/// <param name="components">The selected objects, in the same order as the descriptors.</param>
		/// <returns>An array that holds the value of the property for each selected object, in selection order.</returns>
		public object?[] GetValues(Array components)
		{
			object?[] values = new object?[components.Length];

			for (int i = 0; i < components.Length; i++)
				values[i] = _descriptors[i].GetValue(GetPropertyOwnerForComponent(components, i));

			return values;
		}

		/// <inheritdoc/>
		public override void ResetValue(object component)
		{
			Array a = (Array)component;

			for (int i = 0; i < _descriptors.Length; i++)
				_descriptors[i].ResetValue(GetPropertyOwnerForComponent(a, i));
		}

		/// <inheritdoc/>
		/// <remarks>
		/// A list value replaces the contents of each object's list. Any other value is copied for each object, so the
		/// objects do not share one instance: see <see cref="SetValue"/> for how the copy is made.
		/// </remarks>
		public override void SetValue(object? component, object? value)
		{
			Array a = (Array)component!;

			if (value is IList listValue && typeof(IList).IsAssignableFrom(PropertyType))
			{
				//TODO: Check whether internalValueSet should be configured here too...
				SetCollectionValues(a, listValue);
			}
			else
			{
				_internalValueSet = true;
				for (int i = 0; i < _descriptors.Length; i++)
				{
					object? copy = CopyValue(value);
					object owner = GetPropertyOwnerForComponent(a, i);
					_descriptors[i].SetValue(owner, copy);
				}
				_internalValueSet = false;
				OnValueChanged(component, new PropertyChangedEventArgs(Name));
			}
		}

		/// <inheritdoc/>
		public override bool ShouldSerializeValue(object component)
		{
			Array a = (Array)component;
			for (int i = 0; i < _descriptors.Length; i++)
			{
				if (!_descriptors[i].ShouldSerializeValue(GetPropertyOwnerForComponent(a, i)))
					return false;
			}
			return true;
		}

		/// <inheritdoc/>
		public override Type ComponentType => _descriptors[0].ComponentType;

		/// <inheritdoc/>
		public override TypeConverter Converter => _descriptors[0].Converter;

		/// <inheritdoc/>
		public override string DisplayName => _descriptors[0].DisplayName;

		/// <inheritdoc/>
		public override bool IsLocalizable
		{
			get
			{
				if (_localizable == TriState.Unknown)
				{
					_localizable = _descriptors.All(d => d.IsLocalizable) ? TriState.Yes : TriState.No;
				}
				return _localizable == TriState.Yes;
			}
		}

		/// <inheritdoc/>
		public override bool IsReadOnly
		{
			get
			{
				if (_readOnly == TriState.Unknown)
				{
					_readOnly = _descriptors.Any(d => d.IsReadOnly) ? TriState.Yes : TriState.No;
				}
				return _readOnly == TriState.Yes;
			}
		}

		/// <inheritdoc/>
		public override bool IsBrowsable
		{
			get
			{
				if (_browsable == TriState.Unknown)
				{
					_browsable = _descriptors.All(d => d.IsBrowsable) ? TriState.Yes : TriState.No;
				}
				return _browsable == TriState.Yes;
			}
		}

		/// <summary>
		/// Gets the descriptor of the property for one of the selected objects.
		/// </summary>
		/// <param name="index">The position of the object in the selection.</param>
		/// <returns>The descriptor of the property for the object at <paramref name="index"/>.</returns>
		public PropertyDescriptor this[int index] => _descriptors[index];

		/// <inheritdoc/>
		public override Type PropertyType => _descriptors[0].PropertyType;

		/// <summary>
		/// Gets a value that indicates whether <see cref="GetValue(Array, out bool)"/> returns the merged collection for a
		/// collection property whose values are equal.
		/// </summary>
		/// <value>
		/// <see langword="true"/> to return the merged collection; <see langword="false"/> to return the first object's own
		/// collection. The default is <see langword="true"/>.
		/// </value>
		protected virtual bool ReturnsMergedCollection => true;

		/// <summary>
		/// Gets the value to show when the selected objects do not all have the same value.
		/// </summary>
		/// <param name="firstValue">The value of the property on the first selected object.</param>
		/// <returns>The value to show for the mixed selection. The default implementation returns <see langword="null"/>.</returns>
		protected virtual object? GetMixedValue(object? firstValue)
		{
			return null;
		}

		/// <summary>
		/// Called after the contents of one object's list have been replaced by <see cref="SetValue"/>.
		/// </summary>
		/// <param name="component">The selected object whose list was updated.</param>
		/// <remarks>The default implementation does nothing.</remarks>
		protected virtual void OnCollectionValueSet(object? component)
		{
		}

		private object GetPropertyOwnerForComponent(Array a, int i)
		{
			object propertyOwner = a.GetValue(i)!;
			if (propertyOwner is ICustomTypeDescriptor customTypeDescriptor)
			{
				propertyOwner = customTypeDescriptor.GetPropertyOwner(_descriptors[i]) ?? propertyOwner;
			}
			return propertyOwner;
		}

		private void SetCollectionValues(Array a, IList listValue)
		{
			try
			{
				if (_collection != null)
					_collection.Locked = true;

				object?[] array = new object?[listValue.Count];
				listValue.CopyTo(array, 0);
				for (int i = 0; i < _descriptors.Length; i++)
				{
					if (_descriptors[i].GetValue(GetPropertyOwnerForComponent(a, i)) is IList list)
					{
						list.Clear();
						foreach (object? item in array)
							list.Add(item);

						OnCollectionValueSet(a.GetValue(i));
					}
				}
			}
			finally
			{
				if (_collection != null)
					_collection.Locked = false;
			}
		}

		/// <summary>
		/// Copies a value so each selected object gets its own instance.
		/// </summary>
		/// <remarks>
		/// Value types are returned as is. A reference type is copied with, in order: <see cref="ICloneable"/>, an
		/// <see cref="InstanceDescriptor"/> from its type converter, a string round trip through its type converter, and
		/// finally a <see cref="DataContractSerializer"/> round trip. If none succeeds, the original instance is returned.
		/// </remarks>
		private static object? CopyValue(object? value)
		{
			if (value == null)
			{
				return null;
			}

			Type type = value.GetType();
			if (type.IsValueType)
			{
				return value;
			}

			object? copy = null;
			if (value is ICloneable cloneable)
			{
				copy = cloneable.Clone();
			}
			if (copy == null)
			{
				TypeConverter converter = TypeDescriptor.GetConverter(value);
				if (converter.CanConvertTo(typeof(InstanceDescriptor)))
				{
					var descriptor = (InstanceDescriptor?)converter.ConvertTo(null, CultureInfo.InvariantCulture, value, typeof(InstanceDescriptor));
					if (descriptor != null && descriptor.IsComplete)
					{
						copy = descriptor.Invoke();
					}
				}
				if (copy == null && converter.CanConvertTo(typeof(string)) && converter.CanConvertFrom(typeof(string)))
				{
					string? text = converter.ConvertToInvariantString(value);
					copy = converter.ConvertFromInvariantString(text!);
				}
			}

			return copy ?? CopyWithDataContractSerializer(value, type) ?? value;
		}

		private static object? CopyWithDataContractSerializer(object value, Type type)
		{
			try
			{
				var serializer = new DataContractSerializer(type);
				using var stream = new MemoryStream();
				serializer.WriteObject(stream, value);
				stream.Position = 0;
				return serializer.ReadObject(stream);
			}
			catch (Exception e) when (e is InvalidDataContractException or SerializationException)
			{
				Logging.Debug(e, "Unable to copy a value of type {0}; the selected objects will share one instance.", type);
				return null;
			}
		}

		private sealed class MultiMergeCollection : ICollection
		{
			private object?[] _items = [];

			public MultiMergeCollection(ICollection original)
			{
				SetItems(original);
			}

			public void CopyTo(Array array, int index)
			{
				Array.Copy(_items, 0, array, index, _items.Length);
			}

			public IEnumerator GetEnumerator()
			{
				return _items.GetEnumerator();
			}

			public bool MergeCollection(ICollection newCollection)
			{
				if (!Locked)
				{
					if (_items.Length != newCollection.Count)
					{
						_items = [];
						return false;
					}

					object?[] array = new object?[newCollection.Count];
					newCollection.CopyTo(array, 0);
					for (int i = 0; i < array.Length; i++)
					{
						if ((array[i] == null) != (_items[i] == null) || (_items[i] != null && !_items[i]!.Equals(array[i])))
						{
							_items = [];
							return false;
						}
					}
				}
				return true;
			}

			public void SetItems(ICollection collection)
			{
				if (!Locked)
				{
					_items = new object?[collection.Count];
					collection.CopyTo(_items, 0);
				}
			}

			public int Count => _items.Length;

			public bool Locked { get; set; }

			bool ICollection.IsSynchronized => false;

			object ICollection.SyncRoot => this;
		}

		private enum TriState
		{
			Unknown,
			Yes,
			No
		}
	}
}

using System;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace Xamarin
{
    /// <summary>
    /// System.Resources.Extensions deserializes Image/Icon resources as byte[];
    /// MissionPlanner.Drawing needs converters registered before WinForms init on Mac.
    /// </summary>
    internal static class DrawingTypeConverters
    {
        public static void Register()
        {
            AddTypeConverter(typeof(Bitmap), typeof(BitmapClassConverter));
            AddTypeConverter(typeof(Icon), typeof(IconClassConverter));
            AddTypeConverter(typeof(Font), typeof(FontClassConverter));
        }

        static void AddTypeConverter(Type type, Type converterType)
        {
            TypeDescriptor.AddAttributes(type, new TypeConverterAttribute(converterType));
        }
    }

    public class BitmapClassConverter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
        {
            if (sourceType == typeof(byte[]))
                return true;
            return base.CanConvertFrom(context, sourceType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is byte[] bytes)
                return new Bitmap(new MemoryStream(bytes));
            return base.ConvertFrom(context, culture, value);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string))
                return "___";
            return base.ConvertTo(context, culture, value, destinationType);
        }
    }

    public class IconClassConverter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
        {
            if (sourceType == typeof(byte[]))
                return true;
            return base.CanConvertFrom(context, sourceType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is byte[] bytes)
                return new Icon(new MemoryStream(bytes));
            return base.ConvertFrom(context, culture, value);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string))
                return "___";
            return base.ConvertTo(context, culture, value, destinationType);
        }
    }

    public class FontClassConverter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType)
        {
            if (sourceType == typeof(string))
                return true;
            return base.CanConvertFrom(context, sourceType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                try
                {
                    var parts = s.Split(',');
                    if (parts.Length >= 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var size))
                        return new Font(parts[0].Trim(), size);
                }
                catch
                {
                    // fall through
                }
                return new Font(FontFamily.GenericSansSerif, 8.25f);
            }
            return base.ConvertFrom(context, culture, value);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is Font f)
                return $"{f.FontFamily.Name}, {f.Size}";
            return base.ConvertTo(context, culture, value, destinationType);
        }
    }
}

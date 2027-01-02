using System;
using Chromatics.Enums;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Extensions
{
    public static class EnumExtensions
    {
        public static TAttribute GetAttribute<TAttribute>(this Enum value)
            where TAttribute : Attribute
        {
            // A file from a newer version can hold a value without a name.
            var type = value.GetType();
            if (Enum.GetName(type, value) is not { } name) return null;
            return type.GetField(name).GetCustomAttributes(false).OfType<TAttribute>().SingleOrDefault();
        }

        /// <summary>The colour of a kind of layer. Grey for one this version does not know.</summary>
        public static System.Drawing.Color GetColor(this LayerType type) =>
            type.GetAttribute<DefaultValueAttribute>()?.Value is System.Drawing.Color color ? color : System.Drawing.Color.Gray;

        public static string GetDisplayName(this Enum value)
        {
            var attribute = value.GetAttribute<DisplayAttribute>();
            return attribute == null ? value.ToString() : attribute.Name;
        }
    }
}

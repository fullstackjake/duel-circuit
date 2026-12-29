using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The palette side of a screen that is built once and kept (the shop, the Card Trader, the Album, the deck editor): its
    /// colors were read when it was built, so the first opening after the player picks another palette builds it again. Only a
    /// change of palette does it, never a change of place, so with Classic these screens behave exactly as they always have.
    /// <para>
    /// The old canvas is destroyed and every field of the screen that pointed into it is emptied (<see cref="Forget"/>):
    /// "built already?" tests then read "no", and no list keeps a view of the old canvas. The fields are walked by reflection
    /// because the editor and the Album keep a few hundred of them over some forty files, many filled the first time they're needed.
    /// </para>
    /// </summary>
    public sealed class PaletteRebuild
    {
        private Palette _built = UiTheme.Palette;
        private bool _forced;

        /// <summary>The palette changed since the screen was built (or last asked): build it again. True once per change.</summary>
        public bool Stale()
        {
            if (PaletteMutant.Fresh && !_forced) return _forced = true;
            if (_built == UiTheme.Palette || PaletteMutant.Is("rebuild")) return false;
            _built = UiTheme.Palette;
            return true;
        }

        /// <summary>Destroys the canvas <paramref name="root"/> is on and empties each field of <paramref name="screen"/> that pointed into it.</summary>
        public static void Forget(MonoBehaviour screen, RectTransform root)
        {
#if ENABLE_INPUT_SYSTEM
            PadFocus.Clear(root); // (its zones go with it: Build, or PadInit, gives the new root its own)
#endif
            var canvas = root.parent != null ? root.parent : root;
            foreach (var field in screen.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var value = field.GetValue(screen);
                if (value == null || value is Delegate || !Points(value, canvas, screen.GetType(), 0)) continue;
                if (value is Array array)
                {
                    // An array made with the screen keeps its length; one made by the build is "not built yet" again.
                    if (field.IsInitOnly) Array.Clear(array, 0, array.Length);
                    else field.SetValue(screen, null);
                }
                else if (value is IEnumerable && value.GetType().GetMethod("Clear", Type.EmptyTypes) is MethodInfo clear) clear.Invoke(value, null);
                else if (!field.IsInitOnly) field.SetValue(screen, field.FieldType.IsValueType ? Activator.CreateInstance(field.FieldType) : null);
            }
            canvas.gameObject.SetActive(false); // (Destroy waits for the end of the frame)
            UnityEngine.Object.Destroy(canvas.gameObject);
        }

        /// <summary>
        /// A value that is, or holds, something on that canvas (or something already destroyed): Unity objects, collections,
        /// tuples, and the screen's own nested classes (its views). Never the game's data: other classes aren't looked into.
        /// </summary>
        private static bool Points(object? value, Transform canvas, Type screen, int depth)
        {
            if (value == null || value is string || value is Delegate || depth > 4) return false;
            if (value is UnityEngine.Object o)
            {
                if (o == null) return true;
                var at = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
                return at != null && at.IsChildOf(canvas);
            }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum) return false;
            if (value is IEnumerable many)
            {
                foreach (var item in many) if (Points(item, canvas, screen, depth + 1)) return true;
                return false;
            }
            bool pair = type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>) || type.FullName!.StartsWith("System.ValueTuple"));
            if (!pair && type.DeclaringType != screen) return false;
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (Points(field.GetValue(value), canvas, screen, depth + 1)) return true;
            return false;
        }
    }
}

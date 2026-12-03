using System;
using System.Collections.Generic;
using System.Linq;

namespace EgorLin.Pools
{
    public static class ExtensionsType
    {
        public static IEnumerable<Type> GetTypes<T>()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (System.Reflection.ReflectionTypeLoadException exception)
                {
                    types = exception.Types;
                }

                foreach (var type in types)
                {
                    if (type != null && !type.IsAbstract && !type.ContainsGenericParameters &&
                        typeof(T).IsAssignableFrom(type))
                        yield return type;
                }
            }
        }

        public static string PrettyName(this Type type)
        {
            if (type.IsArray)
                return type.GetElementType().PrettyName() + "[" + new string(',', type.GetArrayRank() - 1) + "]";

            string typeName = type.Name;

            if (type.IsGenericType)
            {
                int indexOf = typeName.IndexOf('`');
                if (indexOf != -1)
                {
                    typeName = typeName.Substring(0, indexOf);
                    typeName += $"<{string.Join(", ", type.GetGenericArguments().Select(PrettyName))}>";
                }
            }

            return typeName;
        }

        public static bool ImplementsInterface(this Type type, Type interfaceType)
        {
            return type != null && interfaceType != null && interfaceType.IsInterface &&
                   interfaceType.IsAssignableFrom(type);
        }
    }
}

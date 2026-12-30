using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Batuta.Tests
{
    // A test is a public method marked [Test]; its name states the behaviour it checks.
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
    }

    public sealed class CheckFailed : Exception
    {
        public CheckFailed(string message) : base(message)
        {
        }
    }

    public static class Check
    {
        public static void True(bool condition, string what)
        {
            if (!condition) throw new CheckFailed(what);
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new CheckFailed(string.Format(CultureInfo.InvariantCulture, "{0}: expected <{1}> but was <{2}>", what, expected, actual));
            }
        }

        public static void Near(double expected, double actual, string what)
        {
            Near(expected, actual, 1e-6, what);
        }

        public static void Near(double expected, double actual, double tolerance, string what)
        {
            if (double.IsNaN(actual) || Math.Abs(expected - actual) > tolerance)
            {
                throw new CheckFailed(string.Format(CultureInfo.InvariantCulture, "{0}: expected <{1}> but was <{2}>", what, expected, actual));
            }
        }

        public static void Sequence<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what)
        {
            string wanted = string.Join(" ", expected.Select(item => Convert.ToString(item, CultureInfo.InvariantCulture)));
            string got = string.Join(" ", actual.Select(item => Convert.ToString(item, CultureInfo.InvariantCulture)));
            if (wanted != got) throw new CheckFailed(string.Format("{0}: expected <{1}> but was <{2}>", what, wanted, got));
        }
    }

    public static class Program
    {
        // Runs every test, or only those whose name contains the first argument.
        public static int Main(string[] args)
        {
            string filter = args.Length > 0 ? args[0] : "";
            int passed = 0;
            var failures = new List<string>();

            foreach (Type type in typeof(Program).Assembly.GetTypes().OrderBy(t => t.FullName))
            {
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                {
                    if (method.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) continue;
                    string name = type.Name + "." + method.Name;
                    if (name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                    try
                    {
                        method.Invoke(method.IsStatic ? null : Activator.CreateInstance(type), null);
                        passed++;
                    }
                    catch (TargetInvocationException error)
                    {
                        Exception cause = error.InnerException ?? error;
                        failures.Add(name + ": " + (cause is CheckFailed ? cause.Message : cause.ToString()));
                    }
                }
            }

            foreach (string failure in failures) Console.WriteLine("FAIL " + failure);
            Console.WriteLine("{0} passed, {1} failed", passed, failures.Count);
            return failures.Count == 0 && passed > 0 ? 0 : 1;
        }
    }
}

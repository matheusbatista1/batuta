using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Batuta.Tests
{
    // Dependencies point inward: Domain knows nothing, Application knows only Domain. This
    // project already fails to build when either layer touches WPF or the outer layers; these
    // tests name the offending file.
    public sealed class ArchitectureTests
    {
        internal static string SourceRoot()
        {
            for (DirectoryInfo folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string candidate = Path.Combine(folder.FullName, "src", "Batuta");
                if (Directory.Exists(candidate)) return candidate;
            }
            throw new CheckFailed("src/Batuta was not found above " + AppDomain.CurrentDomain.BaseDirectory);
        }

        private static List<string> Offenders(string layer, string forbidden)
        {
            var offenders = new List<string>();
            string folder = Path.Combine(SourceRoot(), layer);
            if (!Directory.Exists(folder)) return offenders;

            foreach (string file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
            {
                if (Regex.IsMatch(File.ReadAllText(file), forbidden)) offenders.Add(Path.GetFileName(file));
            }
            return offenders;
        }

        [Test]
        public void domain_depends_on_nothing_else()
        {
            List<string> offenders = Offenders("Domain", @"Batuta\.(Application|Infrastructure|Presentation)|System\.(Windows|IO|Runtime\.InteropServices)|DllImport");
            Check.Equal("", string.Join(", ", offenders), "files reaching outward");
        }

        [Test]
        public void application_depends_only_on_domain()
        {
            List<string> offenders = Offenders("Application", @"Batuta\.(Infrastructure|Presentation)|System\.(Windows|IO|Runtime\.InteropServices)|DllImport");
            Check.Equal("", string.Join(", ", offenders), "files reaching outward");
        }
    }
}

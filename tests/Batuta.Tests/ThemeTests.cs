using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Batuta.Tests
{
    // The screens look their colors up by name, and the two themes are swapped while the app
    // runs. A name that is missing or means two things only fails when that screen opens.
    public sealed class ThemeTests
    {
        private static List<string> Keys(string file)
        {
            string path = Path.Combine(ArchitectureTests.SourceRoot(), "Presentation", "Themes", file);
            return Regex.Matches(File.ReadAllText(path), "x:Key=\"([^\"]+)\"").Cast<Match>().Select(match => match.Groups[1].Value).ToList();
        }

        [Test]
        public void both_themes_define_the_same_colors()
        {
            List<string> dark = Keys("Dark.xaml");
            List<string> light = Keys("Light.xaml");
            Check.True(dark.Count > 0, "the dark theme has colors");
            Check.Equal("", string.Join(", ", dark.Except(light)), "colors only the dark theme has");
            Check.Equal("", string.Join(", ", light.Except(dark)), "colors only the light theme has");
        }

        [Test]
        public void a_color_and_a_style_never_share_a_name()
        {
            // The styles load after the colors, so a shared name would hand a style to whoever
            // asked for the color.
            IEnumerable<string> shared = Keys("Styles.xaml").Intersect(Keys("Dark.xaml"));
            Check.Equal("", string.Join(", ", shared), "names used twice");
        }
    }
}

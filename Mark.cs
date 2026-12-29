using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Runebook
{
    // Unity'ye bağımlı değil: MarkTest.cs oyun olmadan test edebilsin.
    public class Mark
    {
        public long World;
        public float X, Y, Z, Yaw;
        public string Name;

        public string Save()
        {
            var c = CultureInfo.InvariantCulture;
            string name = Name.Replace('\n', ' ').Replace('\r', ' ').Trim();
            return string.Join("|", new[] { World.ToString(c), X.ToString("R", c), Y.ToString("R", c), Z.ToString("R", c), Yaw.ToString("R", c), name });
        }

        // İsim en sonda olduğu için içinde '|' geçebilir.
        public static Mark Load(string text)
        {
            var p = (text ?? "").Split(new[] { '|' }, 6);
            var c = CultureInfo.InvariantCulture;
            var m = new Mark();
            if (p.Length != 6
                || !long.TryParse(p[0], NumberStyles.Integer, c, out m.World)
                || !float.TryParse(p[1], NumberStyles.Float, c, out m.X)
                || !float.TryParse(p[2], NumberStyles.Float, c, out m.Y)
                || !float.TryParse(p[3], NumberStyles.Float, c, out m.Z)
                || !float.TryParse(p[4], NumberStyles.Float, c, out m.Yaw)) return null;
            m.Name = p[5];
            return m;
        }

        public static List<Mark> LoadAll(string text)
        {
            return (text ?? "").Split('\n').Select(Load).Where(m => m != null).ToList();
        }

        public static string SaveAll(IEnumerable<Mark> marks)
        {
            return string.Join("\n", marks.Select(m => m.Save()).ToArray());
        }
    }
}

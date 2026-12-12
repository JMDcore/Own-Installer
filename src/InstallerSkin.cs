using System;
using System.IO;

namespace OwnInstaller
{
    internal sealed class InstallerSkin
    {
        public readonly string Id, Name, WizardStyle, Background, Ink, Accent, HeadingFont;

        InstallerSkin(string id, string name, string style, string background, string ink, string accent, string headingFont)
        {
            Id = id; Name = name; WizardStyle = style; Background = background;
            Ink = ink; Accent = accent; HeadingFont = headingFont;
        }

        public static readonly InstallerSkin[] All = {
            new InstallerSkin("classic", "Clásico", "modern", "#FFFFFF", "#1D2A39", "#196370", "Segoe UI"),
            new InstallerSkin("arcade", "Arcade futurista", "modern dark polar", "#12192E", "#E6FAFF", "#80E8F1", "Consolas"),
            new InstallerSkin("formal", "Formal", "modern light windows11", "#F5F2EB", "#253A50", "#304B65", "Georgia"),
            new InstallerSkin("crypto", "Crypto", "modern dark", "#112622", "#F3E9CB", "#EDD095", "Segoe UI Semibold")
        };

        public static InstallerSkin Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return All[0];
            foreach (var skin in All) if (skin.Id == id) return skin;
            throw new InvalidDataException("El tema de instalador indicado en la receta es desconocido.");
        }

        public override string ToString() { return Name; }
    }
}

using Godot;
using System.Security;

namespace Ghost.Desktop;

public partial class CampaignWorkspace
{
    private static readonly Dictionary<string, Texture2D> SignalIcons = new(StringComparer.Ordinal);

    private static Texture2D? SignalIcon(string name)
    {
        if (SignalIcons.TryGetValue(name, out var cached)) return cached;
        var path = name switch
        {
            "Mission Board" => "<circle cx='12' cy='12' r='8'/><circle cx='12' cy='12' r='3'/><path d='M12 2v4m0 12v4M2 12h4m12 0h4'/>",
            "Workspace" => "<path d='M4 5h16v14H4zM8 9h8m-8 4h5'/>",
            "Terminal" => "<path d='m4 6 6 6-6 6m9 0h7'/>",
            "Files" => "<path d='M3 6h7l3 3h8v11H3z'/>",
            "Network Atlas" => "<path d='M9 2h6v5H9zM2 16h6v5H2zM16 16h6v5h-6zM12 7v5M5 16v-4h14v4'/>",
            "Event Viewer" => "<path d='M2 12h4l3-7 5 14 3-7h5'/>",
            "Evidence Journal" => "<path d='M5 3h14v18H5zM8 8h8m-8 4h8m-8 4h5'/>",
            "Report Desk" => "<path d='M5 3h10l4 4v14H5zM9 12h6m-6 4h6'/>",
            "Inbox" => "<path d='M3 5h18v14H3zM3 5l9 8 9-8'/>",
            "Echo Mentor" => "<circle cx='12' cy='12' r='4'/><path d='M12 2v4m0 12v4M2 12h4m12 0h4M5 5l3 3m8 8 3 3M19 5l-3 3m-8 8-3 3'/>",
            "Operations" => "<path d='M12 2l8 4v6c0 5-3.5 8.5-8 10-4.5-1.5-8-5-8-10V6z'/><path d='m9 12 2 2 4-4'/>",
            _ => "<path d='M4 4h16v16H4zM8 12h8'/>"
        };
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='22' height='22' viewBox='0 0 24 24' fill='none' stroke='#A6B8C8' stroke-width='1.5' stroke-linejoin='round' stroke-linecap='round'>{path}</svg>";
        var texture = SignalTexture(svg);
        if (texture is not null) SignalIcons[name] = texture;
        return texture;
    }

    private static Texture2D? SignalTexture(string svg)
    {
        var image = new Image();
        return image.LoadSvgFromString(svg) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }

    private void AddSignalMark(Container parent)
    {
        const string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='480' height='160' viewBox='0 0 480 160' fill='none'><g stroke='#344657' stroke-width='1'><path d='M0 80h480M240 0v160M140 0l200 160M140 160L340 0'/><circle cx='240' cy='80' r='66'/><circle cx='240' cy='80' r='48'/><circle cx='240' cy='80' r='28'/></g><g stroke='#63E6D4' stroke-width='1.6'><path d='M240 16l55 32v64l-55 32-55-32V48zM240 36l38 22v44l-38 22-38-22V58zM240 36v88M202 58l76 44m0-44-76 44'/><circle cx='240' cy='80' r='7' fill='#080D13'/></g><g fill='#A6B8C8' font-family='monospace' font-size='9'><text x='12' y='17'>SIGNAL / GENESIS</text><text x='374' y='148'>SIMULATION</text></g></svg>";
        AddSignalGraphic(parent, svg, 104);
    }

    private static void AddSignalGraphic(Container parent, string svg, float height)
    {
        var texture = SignalTexture(svg);
        if (texture is null) return;
        parent.AddChild(new TextureRect { Texture = texture, CustomMinimumSize = new Vector2(0, height),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore });
    }

    private void AddTopologyGraphic(Container parent)
    {
        var hosts = _campaign.Inventory().ToArray();
        if (hosts.Length == 0 || hosts.Length > 12) return;
        var positions = new Dictionary<string, (int X, int Y)>(StringComparer.Ordinal);
        int rows = (hosts.Length + 2) / 3;
        for (int i = 0; i < hosts.Length; i++)
            positions[hosts[i].Id] = (100 + i % 3 * 200, 52 + i / 3 * 96);
        var svg = new System.Text.StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' width='600' height='{rows * 96 + 8}' viewBox='0 0 600 {rows * 96 + 8}'>");
        svg.Append("<g stroke='#344657' stroke-width='2' stroke-dasharray='5 4'>");
        foreach (var link in _campaign.Topology())
            if (positions.TryGetValue(link.From, out var a) && positions.TryGetValue(link.To, out var b))
                svg.Append($"<path d='M{a.X} {a.Y}L{b.X} {b.Y}'/>");
        svg.Append("</g>");
        foreach (var host in hosts)
        {
            var p = positions[host.Id];
            svg.Append($"<rect x='{p.X - 83}' y='{p.Y - 26}' width='166' height='52' rx='3' fill='#101923' stroke='#63E6D4'/>");
            svg.Append($"<text x='{p.X}' y='{p.Y - 3}' text-anchor='middle' font-size='12' font-family='monospace' fill='#E8F0F5'>{SecurityElement.Escape(host.Name)}</text>");
            svg.Append($"<text x='{p.X}' y='{p.Y + 15}' text-anchor='middle' font-size='10' font-family='monospace' fill='#A6B8C8'>{SecurityElement.Escape(host.VirtualAddress)}</text>");
        }
        svg.Append("</svg>");
        AddSignalGraphic(parent, svg.ToString(), Math.Min(280, rows * 96 + 8));
    }
}

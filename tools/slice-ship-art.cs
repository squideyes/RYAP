// Cuts docs/design/ship-mockup.webp into the home page's layers: the ship with its sail,
// pencil and labels painted out (mast rebuilt behind them, with bands), the cannons and the
// flag lifted out as sprites, and the title bubble. Coordinates are pixels of the 1086 x 1448 mock-up.
//
//   dotnet run tools/slice-ship-art.cs -- docs/design/ship-mockup.webp Core/RYAP.Web/wwwroot/images

#:property ManagePackageVersionsCentrally=false
#:package SkiaSharp@3.119.1
using SkiaSharp;

var src = SKBitmap.Decode(args.Length > 0 ? args[0] : "design.webp");
var outDir = args.Length > 1 ? args[1] : "out";
int W = src.Width, H = src.Height;
var orig = src.Pixels;
var px = (SKColor[])orig.Clone();
SKColor O(int x, int y) => orig[y * W + x];
void Set(int x, int y, SKColor c) => px[y * W + x] = c;
int Luma(SKColor c) => (c.Red * 3 + c.Green * 6 + c.Blue) / 10;

SKPath Poly(params (float x, float y)[] pts)
{
    var p = new SKPath();
    p.MoveTo(pts[0].x, pts[0].y);
    foreach (var q in pts.Skip(1)) p.LineTo(q.x, q.y);
    p.Close();
    return p;
}
// Rasterises a path to a coverage mask (0..255).
byte[] Mask(SKPath path, float dilate = 0)
{
    using var bm = new SKBitmap(new SKImageInfo(W, H, SKColorType.Alpha8));
    using (var c = new SKCanvas(bm))
    {
        c.Clear(SKColors.Transparent);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = dilate > 0 ? SKPaintStyle.StrokeAndFill : SKPaintStyle.Fill, StrokeWidth = dilate * 2, StrokeJoin = SKStrokeJoin.Round };
        c.DrawPath(path, paint);
    }
    return bm.Bytes.ToArray();
}

// ---- 1. Paper fill where the pencil and sail were
SKColor Paper(int x, int y) => O(990 + x % 90, 520 + y % 320);
var pencil = Poly((248, 434), (540, 434), (540, 444), (610, 444), (610, 434), (835, 434), (835, 426), (885, 426), (885, 434), (984, 434), (984, 506), (248, 506));
var sail = Poly((309, 496), (980, 496), (979, 700), (976, 870), (962, 897), (937, 889), (903, 884), (860, 895), (800, 909), (700, 911),
    (600, 910), (577, 903), (553, 894), (520, 887), (487, 885), (453, 887), (420, 892), (387, 897), (330, 906), (305, 914), (292, 910),
    (300, 885), (308, 850), (316, 805), (326, 740), (327, 700), (321, 640), (314, 560));
pencil.AddPath(sail);
var erase = Mask(pencil);
for (int y = 0; y < H; y++)
for (int x = 0; x < W; x++)
{
    var a = erase[y * W + x];
    if (a == 0) continue;
    var p = Paper(x, y); var o = O(x, y);
    Set(x, y, a == 255 ? p : Lerp(o, p, a / 255f));
}

// ---- 2. Rebuild the hidden length of mast from the visible lower part
const int mTop = 444, mBot = 895;
(float c, float h) top = (565, 16.5f), bot = (514, 19.5f);
var rows = new List<(int y, int l, int r)>();
for (int y = 895; y <= 938; y++)
{
    int l = -1, r = -1;
    for (int x = 470; x < 560; x++) if (Luma(O(x, y)) < 90) { if (l < 0) l = x; r = x; }
    rows.Add((y, l, r));
}
for (int y = mTop; y < mBot; y++)
{
    float t = (y - mTop) / (float)(mBot - mTop);
    float c = top.c + (bot.c - top.c) * t, h = top.h + (bot.h - top.h) * t;
    int k = (y - mTop) % (2 * rows.Count - 2);
    var row = rows[k < rows.Count ? k : 2 * rows.Count - 2 - k];
    float lt = c - h, rt = c + h;
    for (int x = (int)MathF.Floor(lt) - 1; x <= (int)MathF.Ceiling(rt) + 1; x++)
    {
        float u = (x - lt) / (rt - lt);
        float xs = row.l + u * (row.r - row.l);
        var s = Sample(xs, row.y);
        float cov = Math.Clamp(Math.Min(x - (lt - 1), (rt + 1) - x), 0, 1);
        Set(x, y, Lerp(px[y * W + x], s, cov));
    }
}

// ---- 2b. More mast bands up the hidden length, copied from the one above the deck
{
    const int srcMid = 955, srcHalf = 21, reach = 16;
    foreach (var yb in new[] { 575, 660, 745, 830 })
    {
        float t = (yb - mTop) / (float)(mBot - mTop);
        float c = top.c + (bot.c - top.c) * t, k = (top.h + (bot.h - top.h) * t) / srcHalf;
        for (int r = -reach; r <= reach; r++)
        {
            int sy = srcMid + r, l = -1, rr = -1;
            for (int x = 462; x < 548; x++) if (Luma(O(x, sy)) < 90) { if (l < 0) l = x; rr = x; }
            if (l < 0) continue;
            float cs = (l + rr) / 2f, half = (rr - l) / 2f * k;
            int y = yb + r;
            for (int x = (int)MathF.Floor(c - half) - 1; x <= (int)MathF.Ceiling(c + half) + 1; x++)
            {
                float xs = cs + (x - c) / k;
                if (xs < l || xs > rr) continue;
                float cov = Math.Clamp(Math.Min(xs - l + 0.5f, rr - xs + 0.5f), 0, 1);
                Set(x, y, Lerp(px[y * W + x], Sample(xs, sy), cov));
            }
        }
    }
}

// ---- 2c. The loose sheet rope under the sail's old corner (the page draws its own)
{
    var ropePath = Poly((304, 890), (330, 890), (330, 899), (303, 931), (293, 931), (297, 912));
    ropePath.AddPath(Poly((296, 868), (308, 868), (308, 890), (299, 913), (285, 913), (285, 893)));
    var rope = Mask(ropePath);
    for (int y = 865; y < 935; y++)
    for (int x = 285; x < 335; x++)
    {
        var a = rope[y * W + x];
        if (a > 0) Set(x, y, Lerp(px[y * W + x], Paper(x, y), a / 255f));
    }
}

// ---- 2d. The flag: lifted out whole (so the page can make it flutter), paper behind it.
// Anything far enough from the paper's colour, right of the pole, belongs to the flag.
{
    var flagBox = new SKRectI(589, 335, 736, 414);
    var paperTone = new SKColor(253, 237, 203);
    int fw = flagBox.Width, fh = flagBox.Height;
    var alpha = new float[fw * fh];
    for (int y = 0; y < fh; y++)
    for (int x = 0; x < fw; x++)
    {
        var o = O(flagBox.Left + x, flagBox.Top + y);
        var d = Math.Max(Math.Abs(o.Red - paperTone.Red), Math.Max(Math.Abs(o.Green - paperTone.Green), Math.Abs(o.Blue - paperTone.Blue)));
        alpha[y * fw + x] = Math.Clamp((d - 16) / 34f, 0f, 1f);
    }

    using var flag = new SKBitmap(new SKImageInfo(fw, fh, SKColorType.Rgba8888, SKAlphaType.Unpremul));
    for (int y = 0; y < fh; y++)
    for (int x = 0; x < fw; x++)
    {
        var o = O(flagBox.Left + x, flagBox.Top + y);
        flag.SetPixel(x, y, o.WithAlpha((byte)(alpha[y * fw + x] * 255)));

        // The base gets paper wherever the flag (or a pixel next to it) was.
        var cover = 0f;
        for (int ny = Math.Max(0, y - 1); ny <= Math.Min(fh - 1, y + 1); ny++)
        for (int nx = Math.Max(0, x - 1); nx <= Math.Min(fw - 1, x + 1); nx++)
            cover = Math.Max(cover, alpha[ny * fw + nx]);
        if (cover > 0)
            Set(flagBox.Left + x, flagBox.Top + y, Lerp(o, Paper(flagBox.Left + x, flagBox.Top + y), Math.Min(1f, cover * 1.5f)));
    }

    Save(flag, "flag.webp", 90);
    Console.WriteLine($"flag: box {flagBox.Left},{flagBox.Top} {fw}x{fh} (scene y {flagBox.Top - 325})");
}

// ---- 3. Painted labels: "5 of 101", "Back", "Next"
void Clone(int x0, int y0, int x1, int y1, int dx, int dy, int feather = 3)
{
    for (int y = y0; y < y1; y++)
    for (int x = x0; x < x1; x++)
    {
        int edge = Math.Min(Math.Min(x - x0, x1 - 1 - x), Math.Min(y - y0, y1 - 1 - y));
        float a = Math.Clamp((edge + 1) / (float)feather, 0, 1);
        Set(x, y, Lerp(px[y * W + x], O(x + dx, y + dy), a));
    }
}
CloneRows(458, 1041, 612, 1079, y => y < 1060 ? y - 20 : 1041 - (y - 1060));
Clone(330, 1106, 409, 1143, -75, 0);
Clone(651, 1106, 731, 1143, -75, 0);

void CloneRows(int x0, int y0, int x1, int y1, Func<int, int> srcY, int feather = 3)
{
    for (int y = y0; y < y1; y++)
    for (int x = x0; x < x1; x++)
    {
        int edge = Math.Min(Math.Min(x - x0, x1 - 1 - x), Math.Min(y - y0, y1 - 1 - y));
        float a = Math.Clamp((edge + 1) / (float)feather, 0, 1);
        Set(x, y, Lerp(px[y * W + x], O(x, srcY(y)), a));
    }
}

// ---- 4. Cannons: lift each barrel out, patch the hull behind it
var dark = new SKColor(0x22, 0x1d, 0x1a);
var left = Poly((276, 1047), (279, 1029), (287, 1018), (299, 1011), (313, 1010), (323, 1014), (329, 1024), (345, 1026), (365, 1028), (381, 1031),
    (398, 1033), (404, 1044), (404, 1058), (405, 1062), (408, 1073), (404, 1085), (395, 1090), (370, 1092), (358, 1089), (335, 1085),
    (322, 1083), (298, 1082), (285, 1078), (277, 1068));
var right = Poly((787, 1047), (785, 1031), (778, 1021), (765, 1016), (751, 1016), (743, 1022), (741, 1026), (720, 1030), (695, 1033), (682, 1035),
    (668, 1038), (659, 1043), (657, 1060), (657, 1080), (663, 1085), (680, 1092), (697, 1090), (720, 1087), (742, 1079), (752, 1080),
    (770, 1083), (780, 1076), (786, 1063));
var sprites = new List<(string name, SKRectI box)>();
Lift("cannon-port", left, new SKRectI(336, 1025, 410, 1092), new SKRectI(270, 1006, 412, 1096),
    x => x < 336, (x, y) => x < 319 ? O(x < 300 ? x - 22 : x - 44, y) : O(746 - x, y));
Lift("cannon-starboard", right, new SKRectI(657, 1026, 727, 1091), new SKRectI(653, 1012, 790, 1096),
    x => x > 726, (x, y) => x > 742 ? O(x + 50, y - 10) : O(637 + (int)((742 - x) * 20 / 15f), y));

void Lift(string name, SKPath outline, SKRectI opening, SKRectI box, Func<int, bool> onHull, Func<int, int, SKColor> patch)
{
    var m = Mask(outline);
    var md = Mask(outline, 2);
    using var spr = new SKBitmap(new SKImageInfo(box.Width, box.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
    var sp = new SKColor[box.Width * box.Height];
    for (int y = box.Top; y < box.Bottom; y++)
    for (int x = box.Left; x < box.Right; x++)
    {
        var o = O(x, y);
        int a = m[y * W + x];
        bool wood = o.Red > 140 && o.Red - o.Blue > 55 && o.Green > 70;
        if (onHull(x) && wood) a = 0;
        sp[(y - box.Top) * box.Width + x - box.Left] = o.WithAlpha((byte)a);
        int ad = md[y * W + x];
        if (ad == 0) continue;
        var fill = patch(x, y);
        Set(x, y, Lerp(px[y * W + x], fill, ad / 255f));
    }
    for (int y = opening.Top; y < opening.Bottom; y++)
    for (int x = opening.Left; x < opening.Right; x++) Set(x, y, dark);
    spr.Pixels = sp;
    Save(spr, $"{name}.webp", 92);
    Console.WriteLine($"{name}: box {box.Left},{box.Top} {box.Width}x{box.Height}; opening {opening.Left},{opening.Top}-{opening.Right},{opening.Bottom}");
}

// ---- 5. Write the layers
var shipBox = new SKRectI(0, 325, W, 1216);
src.Pixels = px;
using (var ship = new SKBitmap(shipBox.Width, shipBox.Height))
{
    src.ExtractSubset(ship, shipBox);
    Save(ship, "ship.webp", 88);
    Console.WriteLine($"ship: {shipBox.Left},{shipBox.Top} {shipBox.Width}x{shipBox.Height}");
}
var titleBox = new SKRectI(225, 26, 982, 166);
using (var title = new SKBitmap(titleBox.Width, titleBox.Height))
{
    using var o2 = SKBitmap.Decode(args.Length > 0 ? args[0] : "design.webp");
    o2.ExtractSubset(title, titleBox);
    Save(title, "title.webp", 90);
    Console.WriteLine($"title: {titleBox.Width}x{titleBox.Height}");
}

void Save(SKBitmap b, string file, int q)
{
    using var img = SKImage.FromBitmap(b);
    var fmt = file.EndsWith(".png", StringComparison.Ordinal) ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Webp;
    using var data = img.Encode(fmt, q);
    using var f = File.Create(Path.Combine(outDir, file));
    data.SaveTo(f);
}
SKColor Sample(float x, int y)
{
    int x0 = (int)MathF.Floor(x); float f = x - x0;
    return Lerp(O(x0, y), O(x0 + 1, y), f);
}
static SKColor Lerp(SKColor a, SKColor b, float t) => new(
    (byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), 255);

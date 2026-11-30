namespace PlayTestSite.Api;

/// <summary>
/// The fixture's one picture, created for this fixture (a blue square, an orange circle and a white triangle; no
/// text). The frontend carries the same picture as an asset (frontend/assets/fixture-picture.svg) for its image with
/// alternative text; the backend answers it late for the slow page.
/// </summary>
public static class FixturePicture
{
    /// <summary>The picture as SVG text (identical to frontend/assets/fixture-picture.svg).</summary>
    public const string Svg =
        "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"64\" height=\"64\" viewBox=\"0 0 64 64\">\n"
        + "  <rect width=\"64\" height=\"64\" fill=\"#1d4ed8\"/>\n"
        + "  <circle cx=\"32\" cy=\"32\" r=\"20\" fill=\"#f97316\"/>\n"
        + "  <polygon points=\"32,18 45,42 19,42\" fill=\"#ffffff\"/>\n"
        + "</svg>\n";
}

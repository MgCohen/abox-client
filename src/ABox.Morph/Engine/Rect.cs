namespace ABox.Morph;

// A geometry snapshot from the DOM, container-relative (left/top measured from the
// MorphLayout container's box). Serializes to/from the camelCase {left,top,width,height}
// the JS measure/play primitives speak. The single shared shape across the FLIP seam.
public readonly record struct Rect(double Left, double Top, double Width, double Height);

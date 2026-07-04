namespace ABox.Morph;

// Which phases of a screen a storyboard controls. Anything a direction does NOT control falls
// back to the engine's default random-depth formula (engine.css), so a sequence is always
// additive — you script the side(s) you care about and the rest stays "morph".
//   Enter   = script the entrance; exit uses the default exit motion.
//   Exit    = script the exit; entrance uses the default entrance motion.
//   Both    = two independent timelines (Steps for enter, ExitSteps for exit).
//   Reverse = one timeline, played forward on enter and mirrored on exit (last in, first out).
public enum MorphSequenceDirection
{
    Enter,
    Exit,
    Both,
    Reverse,
}

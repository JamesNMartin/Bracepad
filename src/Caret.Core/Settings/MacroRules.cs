using static Caret.Core.Sci;
namespace Caret.Core;

/// <summary>
/// Which steps of a macro may be sent to the editor control. It takes addresses in memory with many of its messages, and
/// macros come from a file, so only the messages that recording can produce are sent, and text only as text.
/// </summary>
public static class MacroRules
{
    public static readonly HashSet<int> Text = [SCI_REPLACESEL, SCI_ADDTEXT, SCI_INSERTTEXT, SCI_APPENDTEXT, SCI_SEARCHNEXT, SCI_SEARCHPREV];
    // Those with a key binding (keys.json) come on top.
    static readonly HashSet<int> Plain =
    [
        SCI_CUT, SCI_COPY, SCI_PASTE, SCI_CLEAR, SCI_CLEARALL, SCI_SELECTALL, SCI_GOTOLINE, SCI_GOTOPOS, SCI_SEARCHANCHOR, SCI_CANCEL, SCI_UNDO, SCI_REDO, SCI_NEWLINE, SCI_TAB, SCI_BACKTAB, SCI_FORMFEED,
        SCI_DELETEBACK, SCI_DELETEBACKNOTLINE, SCI_EDITTOGGLEOVERTYPE, SCI_LOWERCASE, SCI_UPPERCASE, SCI_LINECUT, SCI_LINECOPY, SCI_LINEDELETE, SCI_LINETRANSPOSE, SCI_LINEREVERSE, SCI_LINEDUPLICATE, SCI_SELECTIONDUPLICATE,
        SCI_DELLINELEFT, SCI_DELLINERIGHT, SCI_DELWORDLEFT, SCI_DELWORDRIGHT, SCI_DELWORDRIGHTEND, SCI_COPYALLOWLINE, SCI_SETSELECTIONMODE, SCI_VERTICALCENTRECARET, SCI_MOVESELECTEDLINESUP, SCI_MOVESELECTEDLINESDOWN, SCI_SCROLLTOSTART, SCI_SCROLLTOEND,
    ];
    public static bool Allows(MacroStep step, IEnumerable<int> bound) => step.Type switch { 0 => !Text.Contains(step.Message) && (Plain.Contains(step.Message) || bound.Contains(step.Message)), 1 => Text.Contains(step.Message), _ => true };
}

namespace Caret;
/// <summary>Dock panel that follows what happens in the editors.</summary>
public abstract class CaretPanel(MainWindow main) : DockPanel_
{
    protected MainWindow Main => main; protected bool IsVisible => main.Dock.IsActive(this);
    public virtual void ThemeChanged() { } public virtual void CaretMoved() { } public virtual void TextChanged(DocBuffer d) { } public virtual void DocsChanged() { } public virtual void DocActivated() { } public virtual void Scrolled(EditorView v) { }
}

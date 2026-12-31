using System.Drawing;
using System.Windows.Forms;

namespace Glasshouse.Music {
    // Expose the painted badge without introducing another window over the glass.
    sealed partial class MusicWindow {
        protected override AccessibleObject CreateAccessibilityInstance(){
            return new MusicAccessible(this);
        }
        sealed class MusicAccessible : Control.ControlAccessibleObject {
            readonly MusicWindow window;
            readonly SourceAccessible badge;
            public MusicAccessible(MusicWindow owner):base(owner){
                window=owner;badge=new SourceAccessible(owner,this);
            }
            public override int GetChildCount(){return window.HasSource?1:0;}
            public override AccessibleObject GetChild(int index){return index==0 && window.HasSource?badge:null;}
            public override AccessibleObject GetFocused(){return window.SourceFocus && window.HasSource?badge:base.GetFocused();}
            public override AccessibleObject HitTest(int x,int y){
                return window.HasSource && badge.Bounds.Contains(x,y)?badge:base.HitTest(x,y);
            }
        }
        sealed class SourceAccessible : AccessibleObject {
            readonly MusicWindow window;
            readonly AccessibleObject parent;
            public SourceAccessible(MusicWindow owner,AccessibleObject root){window=owner;parent=root;}
            public override AccessibleObject Parent {get{return parent;}}
            public override string Name {get{return window.HasSource?"Media source, "+window.active.Source.Name:"Media source";}}
            public override AccessibleRole Role {get{return AccessibleRole.PushButton;}}
            public override string DefaultAction {get{return "Open";}}
            public override void DoDefaultAction(){window.OpenPlayer();}
            public override Rectangle Bounds {get{return window.HasSource?window.RectangleToScreen(window.SourceBounds):Rectangle.Empty;}}
            public override AccessibleStates State {get{
                if(!window.HasSource)return AccessibleStates.Invisible;
                return AccessibleStates.Focusable | (window.SourceFocus?AccessibleStates.Focused:AccessibleStates.None);
            }}
        }
    }
}

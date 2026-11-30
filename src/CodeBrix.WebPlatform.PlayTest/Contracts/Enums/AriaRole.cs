/*
 * MIT License
 *
 * Copyright (c) Microsoft Corporation.
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

// Adapted for CodeBrix.WebPlatform.PlayTest: namespace changed, serialization attributes removed,
// documentation written.

namespace CodeBrix.WebPlatform.PlayTest; //was previously: Microsoft.Playwright;

/// <summary>
/// The ARIA roles a locator can match with <c>GetByRole</c> and an assertion can check with
/// <see cref="ILocatorAssertions.ToHaveRoleAsync"/>. Each member stands for the role of the same name in lower case.
/// </summary>
public enum AriaRole
{
    /// <summary>The <c>alert</c> role: an important, usually time-sensitive message announced to the user.</summary>
    Alert,
    /// <summary>The <c>alertdialog</c> role: a dialog that interrupts the user with an alert message and asks for a response.</summary>
    Alertdialog,
    /// <summary>The <c>application</c> role: a region the author declares to behave like a desktop application.</summary>
    Application,
    /// <summary>The <c>article</c> role: a self-contained piece of content, such as a post or a story.</summary>
    Article,
    /// <summary>The <c>banner</c> role: the site-wide header area of a page.</summary>
    Banner,
    /// <summary>The <c>blockquote</c> role: a quotation from another source.</summary>
    Blockquote,
    /// <summary>The <c>button</c> role: something the user activates to perform an action.</summary>
    Button,
    /// <summary>The <c>caption</c> role: the caption of a table, figure or grid.</summary>
    Caption,
    /// <summary>The <c>cell</c> role: a cell in a table.</summary>
    Cell,
    /// <summary>The <c>checkbox</c> role: a control with checked, unchecked and sometimes mixed states.</summary>
    Checkbox,
    /// <summary>The <c>code</c> role: a fragment of computer code.</summary>
    Code,
    /// <summary>The <c>columnheader</c> role: the header cell of a column.</summary>
    Columnheader,
    /// <summary>The <c>combobox</c> role: an input that controls a pop-up list of choices, such as a single <c>&lt;select&gt;</c>.</summary>
    Combobox,
    /// <summary>The <c>complementary</c> role: supporting content beside the main content, such as a sidebar.</summary>
    Complementary,
    /// <summary>The <c>contentinfo</c> role: the site-wide footer area of a page.</summary>
    Contentinfo,
    /// <summary>The <c>definition</c> role: the definition of a term.</summary>
    Definition,
    /// <summary>The <c>deletion</c> role: content marked as removed.</summary>
    Deletion,
    /// <summary>The <c>dialog</c> role: a dialog or window separate from the rest of the page.</summary>
    Dialog,
    /// <summary>The <c>directory</c> role: a list of references to members of a group (deprecated in ARIA 1.2).</summary>
    Directory,
    /// <summary>The <c>document</c> role: a region containing document content.</summary>
    Document,
    /// <summary>The <c>emphasis</c> role: emphasised text.</summary>
    Emphasis,
    /// <summary>The <c>feed</c> role: a scrollable list of articles that loads more as the user scrolls.</summary>
    Feed,
    /// <summary>The <c>figure</c> role: a figure, such as an illustration with its caption.</summary>
    Figure,
    /// <summary>The <c>form</c> role: a region holding a form.</summary>
    Form,
    /// <summary>The <c>generic</c> role: a container with no meaning of its own, such as a plain <c>&lt;div&gt;</c> or <c>&lt;span&gt;</c>.</summary>
    Generic,
    /// <summary>The <c>grid</c> role: an interactive table whose cells can be navigated with the keyboard.</summary>
    Grid,
    /// <summary>The <c>gridcell</c> role: a cell in a grid or tree grid.</summary>
    Gridcell,
    /// <summary>The <c>group</c> role: a set of related user-interface objects.</summary>
    Group,
    /// <summary>The <c>heading</c> role: a heading for a section of the page.</summary>
    Heading,
    /// <summary>The <c>img</c> role: an image.</summary>
    Img,
    /// <summary>The <c>insertion</c> role: content marked as added.</summary>
    Insertion,
    /// <summary>The <c>link</c> role: a reference to another resource, which navigates when activated.</summary>
    Link,
    /// <summary>The <c>list</c> role: a list of items.</summary>
    List,
    /// <summary>The <c>listbox</c> role: a list from which the user selects one or more choices.</summary>
    Listbox,
    /// <summary>The <c>listitem</c> role: an item in a list.</summary>
    Listitem,
    /// <summary>The <c>log</c> role: a region where new information is added in order, such as a chat log.</summary>
    Log,
    /// <summary>The <c>main</c> role: the main content of a page.</summary>
    Main,
    /// <summary>The <c>marquee</c> role: a region of changing, non-essential information.</summary>
    Marquee,
    /// <summary>The <c>math</c> role: a mathematical expression.</summary>
    Math,
    /// <summary>The <c>meter</c> role: a scalar measurement within a known range.</summary>
    Meter,
    /// <summary>The <c>menu</c> role: a list of choices or commands.</summary>
    Menu,
    /// <summary>The <c>menubar</c> role: a menu that usually stays visible, laid out horizontally.</summary>
    Menubar,
    /// <summary>The <c>menuitem</c> role: an item in a menu or menu bar.</summary>
    Menuitem,
    /// <summary>The <c>menuitemcheckbox</c> role: a menu item that can be checked and unchecked.</summary>
    Menuitemcheckbox,
    /// <summary>The <c>menuitemradio</c> role: a menu item in a group of which only one can be checked.</summary>
    Menuitemradio,
    /// <summary>The <c>navigation</c> role: a collection of navigation links.</summary>
    Navigation,
    /// <summary>The <c>none</c> role: an element whose own role is removed (a synonym of presentation).</summary>
    None,
    /// <summary>The <c>note</c> role: a parenthetic or ancillary note.</summary>
    Note,
    /// <summary>The <c>option</c> role: an option in a list box or combo box.</summary>
    Option,
    /// <summary>The <c>paragraph</c> role: a paragraph of text.</summary>
    Paragraph,
    /// <summary>The <c>presentation</c> role: an element whose own role is removed, kept only for layout.</summary>
    Presentation,
    /// <summary>The <c>progressbar</c> role: a display of the progress of a task.</summary>
    Progressbar,
    /// <summary>The <c>radio</c> role: a radio button: one of a group of which only one can be checked.</summary>
    Radio,
    /// <summary>The <c>radiogroup</c> role: a group of radio buttons.</summary>
    Radiogroup,
    /// <summary>The <c>region</c> role: a significant section of the page with an accessible name.</summary>
    Region,
    /// <summary>The <c>row</c> role: a row of cells in a table, grid or tree grid.</summary>
    Row,
    /// <summary>The <c>rowgroup</c> role: a group of rows, such as a table body.</summary>
    Rowgroup,
    /// <summary>The <c>rowheader</c> role: the header cell of a row.</summary>
    Rowheader,
    /// <summary>The <c>scrollbar</c> role: a control that scrolls content in a viewing area.</summary>
    Scrollbar,
    /// <summary>The <c>search</c> role: a region that holds the search facility of the page.</summary>
    Search,
    /// <summary>The <c>searchbox</c> role: a text box intended for search terms.</summary>
    Searchbox,
    /// <summary>The <c>separator</c> role: a divider between sections or groups of items.</summary>
    Separator,
    /// <summary>The <c>slider</c> role: an input for choosing a value from a range.</summary>
    Slider,
    /// <summary>The <c>spinbutton</c> role: an input for a value in a range that is stepped up and down.</summary>
    Spinbutton,
    /// <summary>The <c>status</c> role: a region with advisory information that is not urgent.</summary>
    Status,
    /// <summary>The <c>strong</c> role: strongly emphasised text.</summary>
    Strong,
    /// <summary>The <c>subscript</c> role: subscript text.</summary>
    Subscript,
    /// <summary>The <c>superscript</c> role: superscript text.</summary>
    Superscript,
    /// <summary>The <c>switch</c> role: an on/off control.</summary>
    Switch,
    /// <summary>The <c>tab</c> role: a tab in a tab list.</summary>
    Tab,
    /// <summary>The <c>table</c> role: a table of data.</summary>
    Table,
    /// <summary>The <c>tablist</c> role: a list of tabs.</summary>
    Tablist,
    /// <summary>The <c>tabpanel</c> role: the content panel shown for a tab.</summary>
    Tabpanel,
    /// <summary>The <c>term</c> role: a term that is defined elsewhere.</summary>
    Term,
    /// <summary>The <c>textbox</c> role: an input for free-form text.</summary>
    Textbox,
    /// <summary>The <c>time</c> role: a specific time or date.</summary>
    Time,
    /// <summary>The <c>timer</c> role: a numeric counter of elapsed or remaining time.</summary>
    Timer,
    /// <summary>The <c>toolbar</c> role: a collection of commonly used controls.</summary>
    Toolbar,
    /// <summary>The <c>tooltip</c> role: a pop-up that describes an element.</summary>
    Tooltip,
    /// <summary>The <c>tree</c> role: a hierarchical list whose items can be expanded and collapsed.</summary>
    Tree,
    /// <summary>The <c>treegrid</c> role: a grid whose rows can be expanded and collapsed like a tree.</summary>
    Treegrid,
    /// <summary>The <c>treeitem</c> role: an item in a tree.</summary>
    Treeitem,
}

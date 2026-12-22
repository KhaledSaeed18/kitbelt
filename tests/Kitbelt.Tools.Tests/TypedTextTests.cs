using Kitbelt.Tools.Inspect;

namespace Kitbelt.Tools.Tests;

public class TypedTextTests
{
    private const int CheckBox = 50002;
    private const int Edit = 50004;
    private const int Slider = 50015;
    private const int Text = 50020;
    private const int Group = 50026;
    private const int Document = 50030;

    // As Edge says it, once for a text that can be edited and once for one that can't.
    private const string Editable = "expanded=false;multiline=false;multiselectable=false;required=false;hasactions=false";
    private const string Fixed = "readonly=true;" + Editable;

    [Theory]
    [InlineData(Text, Editable, true)]
    [InlineData(Group, Editable, true)]
    [InlineData(Text, Fixed, false)]
    [InlineData(Group, Fixed, false)]
    [InlineData(CheckBox, Editable, false)]
    [InlineData(Edit, Editable, false)]
    [InlineData(Text, "", false)]
    public void A_text_that_can_be_edited_was_typed(int type, string aria, bool isTyped) =>
        Assert.Equal(isTyped, TypedText.IsEditable(type, aria));

    [Theory]
    [InlineData(Edit, true, true)]
    [InlineData(Document, true, true)]
    [InlineData(Document, false, false)]
    [InlineData(Edit, false, false)]
    [InlineData(Slider, true, false)]
    public void Only_what_is_in_a_box_was_typed(int type, bool canChange, bool isBox) =>
        Assert.Equal(isBox, TypedText.IsBox(type, canChange));
}

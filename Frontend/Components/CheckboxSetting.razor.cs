using Microsoft.AspNetCore.Components;
namespace Frontend.Components;
public partial class CheckboxSetting : SettingBase<bool>
{
	[Parameter] public RenderFragment ChildContent { get; set; } = default!;
}

using Microsoft.AspNetCore.Components;

namespace Frontend.Components;
public partial class NumberSetting : SettingBase<int>
{
	[Parameter] public string Unit { get; set; } = string.Empty;
}
using Microsoft.AspNetCore.Components;
namespace Frontend.Components;
public partial class TextSetting : SettingBase<string>
{
	[Parameter] public string Placeholder { get; set; } = "";
}

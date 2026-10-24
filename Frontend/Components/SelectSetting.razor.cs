using Microsoft.AspNetCore.Components;
namespace Frontend.Components;
public partial class SelectSetting : SettingBase<string>
{
	[Parameter, EditorRequired] public string[] Options { get; set; }
}
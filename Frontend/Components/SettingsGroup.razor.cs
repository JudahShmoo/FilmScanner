using Microsoft.AspNetCore.Components;
namespace Frontend.Components;
public partial class SettingsGroup
{
	[Parameter] public string Name { get; set; } = "";
	[Parameter] public RenderFragment? ChildContent { get; set; }
}
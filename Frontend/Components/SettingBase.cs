using Microsoft.AspNetCore.Components;
namespace Frontend.Components;

public abstract class SettingBase<T> : ComponentBase
{
	[Parameter, EditorRequired] public string Name { 
		get;
		set
		{
			field = value;
			if (string.IsNullOrWhiteSpace(Key))
				Key = field.Replace(" ", "");
		}
	}
	[Parameter] public string Key { get; set; } = default!;
	public T Value {
		get;
		set
		{
			field = value;
			StateHasChanged();
		}
	} = default!;
}
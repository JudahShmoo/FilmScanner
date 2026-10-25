using Microsoft.AspNetCore.Components;
namespace Frontend.Components;

public abstract class SettingBase<T> : ComponentBase
{
	[Parameter, EditorRequired] public string Name
	{
		get;
		set
		{
			field = value;
			if (string.IsNullOrWhiteSpace(Key))
				Key = field.Replace(" ", "");
		}
	} = "";
	[Parameter] public string Key { get; set; } = default!;
	private Action<T>? onSettingChanged;
	public T Value {
		get;
		set
		{
			field = value;
			onSettingChanged?.Invoke(field);
			StateHasChanged();
		}
	} = default!;

	protected override void OnInitialized()
	{
		base.OnInitialized();
		onSettingChanged = ConfigManager.RegisterSetting<T>(Key, (val) => Value = val);
	}
}
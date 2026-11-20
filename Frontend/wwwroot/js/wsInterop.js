window.wsInterop = {
    initialize: function (dotNetObj) {
        const loc = window.location;
        const protocol = loc.protocol === "https:" ? "wss" : "ws";
        const port = loc.port ? `:${loc.port}` : "";
        const wsUrl = `${protocol}://${loc.hostname}${port}/ws`;
        const ws = new WebSocket(wsUrl);

        ws.onopen = () => dotNetObj.invokeMethodAsync("CallOnOpen");
        ws.onclose = () => dotNetObj.invokeMethodAsync("CallOnClose");
        ws.onerror = () => dotNetObj.invokeMethodAsync("CallOnError");

        ws.onmessage = (event) => {
            if (typeof event.data === "string") {
                dotNetObj.invokeMethodAsync("CallOnMessageString", event.data);
            } else {
                event.data.arrayBuffer().then(buffer => {
                    const bytes = new Uint8Array(buffer);
                    dotNetObj.invokeMethodAsync("CallOnMessageBytes", bytes);
                });
            }
        };

        window.wsInterop.send = (msg) => ws.send(msg);
    }
};
window.wsInterop = {
    connect: function (url, dotNetObj) {
        const ws = new WebSocket(url);

        ws.binaryType = "arraybuffer";

        ws.onopen = () => dotNetObj.invokeMethodAsync("OnOpen");
        ws.onclose = () => dotNetObj.invokeMethodAsync("OnClose");
        ws.onerror = () => dotNetObj.invokeMethodAsync("OnError");

        ws.onmessage = (event) => {
            if (typeof event.data === "string") {
                dotNetObj.invokeMethodAsync("OnMessageString", event.data);
            } else {
                event.data.arrayBuffer().then(buffer => {
                    const bytes = new Uint8Array(buffer);
                    dotNetObj.invokeMethodAsync("OnMessageBytes", bytes);
                });
            }
        };

        window._ws = ws;
    },

    send: function (msg) {
        if (window._ws && window._ws.readyState === WebSocket.OPEN) {
            window._ws.send(msg);
        }
    }
};
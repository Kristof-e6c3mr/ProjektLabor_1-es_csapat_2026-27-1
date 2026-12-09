window.riportExport = {
    letoltes: function (fajlNev, base64Tartalom) {
        const binaris = atob(base64Tartalom);
        const bajtok = new Uint8Array(binaris.length);
        for (let i = 0; i < binaris.length; i++) {
            bajtok[i] = binaris.charCodeAt(i);
        }
        const blob = new Blob([bajtok], { type: "text/csv;charset=utf-8;" });
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = url;
        link.download = fajlNev;
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
        URL.revokeObjectURL(url);
    }
};

// Saves a file produced in .NET (e.g. an .xlsx from ExcelWorkbookBuilder) to the user's Downloads.
window.downloadFileFromStream = async (fileName, streamRef) => {
    const buffer = await streamRef.arrayBuffer();
    const url = URL.createObjectURL(new Blob([buffer]));
    const a = document.createElement('a');
    a.href = url;
    a.download = fileName ?? 'download';
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
};

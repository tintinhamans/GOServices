export function getSelection(element) {
  return [element.selectionStart, element.selectionEnd];
}

export function setValue(element, value, start, end) {
  element.value = value;
  element.focus();
  element.setSelectionRange(start, end);
}

export function attach(element, dotNetRef) {
  element.addEventListener("keydown", (event) => {
    if ((event.ctrlKey || event.metaKey) && !event.altKey && event.key.toLowerCase() === "b") {
      event.preventDefault();
      dotNetRef.invokeMethodAsync("BoldFromKeyboard");
    }
  });
}

export function click(element) {
  element.value = "";
  element.click();
}

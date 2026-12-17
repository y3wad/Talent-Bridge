"""The Community Forensics fake-image detector (OwensLab/commfor-model-384, MIT licence).

The published weights belong to a timm ViT-Small/16 at 384x384 whose head was replaced by one output (the logit of
"fake"). Instead of copying the authors' training code, the weights are loaded straight into the same timm
architecture. Preprocessing follows their test path: pixels scaled to 0..1, then ImageNet mean and std.
"""

from __future__ import annotations

from typing import Protocol, Sequence

import numpy as np
import torch
from PIL import Image

MODEL_REPO = "OwensLab/commfor-model-384"
INPUT_SIZE = 384

_MEAN = torch.tensor([0.485, 0.456, 0.406]).view(3, 1, 1)
_STD = torch.tensor([0.229, 0.224, 0.225]).view(3, 1, 1)


class FakeDetector(Protocol):
    name: str

    def predict(self, crops: Sequence[Image.Image]) -> list[float]:
        """Probability (0 to 1) that each 384x384 crop is AI-generated or edited."""


def to_tensor(image: Image.Image) -> torch.Tensor:
    if image.size != (INPUT_SIZE, INPUT_SIZE):
        raise ValueError(f"Crops must be {INPUT_SIZE}x{INPUT_SIZE}, got {image.size}.")
    array = np.asarray(image.convert("RGB"), dtype=np.float32) / 255.0
    tensor = torch.from_numpy(array).permute(2, 0, 1)
    return (tensor - _MEAN) / _STD


class CommForDetector:
    name = MODEL_REPO

    def __init__(self, device: str = "cpu", revision: str | None = None) -> None:
        import timm
        from huggingface_hub import hf_hub_download
        from safetensors.torch import load_file

        model = timm.create_model("vit_small_patch16_384", pretrained=False, num_classes=1)
        weights = load_file(hf_hub_download(MODEL_REPO, "model.safetensors", revision=revision))
        # The authors' wrapper keeps the timm model in an attribute named "vit".
        state = {key.removeprefix("vit."): value for key, value in weights.items()}
        model.load_state_dict(state, strict=True)
        self.device = torch.device(device)
        self.model = model.to(self.device).eval()

    def predict(self, crops: Sequence[Image.Image]) -> list[float]:
        if not crops:
            return []
        batch = torch.stack([to_tensor(crop) for crop in crops]).to(self.device)
        with torch.inference_mode():
            logits = self.model(batch).squeeze(1)
        return [float(p) for p in torch.sigmoid(logits).cpu()]

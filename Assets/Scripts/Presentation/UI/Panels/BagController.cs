using System;
using Data.CommonData;
using Infrastructure.EventSystem;

namespace Presentation.UI
{
    public interface IBagView
    {
        void Render(BagViewState state);
    }

    public sealed class BagController
    {
        private readonly BagModel _model;
        private readonly IPlayerAssetCommands _assetCommands;

        private IBagView _view;
        private object _eventOwner;
        private ItemDetailPopup _detailPopup;

        public BagController(
            BagModel model,
            IPlayerAssetCommands assetCommands)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _assetCommands = assetCommands
                ?? throw new ArgumentNullException(nameof(assetCommands));
        }

        public void Open(IBagView view, object eventOwner)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _eventOwner = eventOwner
                ?? throw new ArgumentNullException(nameof(eventOwner));

            EventBus.Subscribe<PlayerAssetLoadStartedEvent>(
                _eventOwner,
                OnAssetLoadStarted);
            EventBus.Subscribe<PlayerAssetLoadCompletedEvent>(
                _eventOwner,
                OnAssetLoadCompleted);
            EventBus.Subscribe<PlayerAssetLoadFailedEvent>(
                _eventOwner,
                OnAssetLoadFailed);
            EventBus.Subscribe<PlayerAssetSynthesisCompletedEvent>(
                _eventOwner,
                OnSynthesisCompleted);
            EventBus.Subscribe<PlayerAssetSynthesisFailedEvent>(
                _eventOwner,
                OnSynthesisFailed);
            EventBus.Subscribe<PlayerAssetGachaCompletedEvent>(
                _eventOwner,
                OnGachaCompleted);

            Refresh();
        }

        public void Close()
        {
            if (_eventOwner != null)
            {
                EventBus.UnsubscribeAll(_eventOwner);
            }

            _detailPopup = null;
            _view = null;
            _eventOwner = null;
            _model.ResetTransientState();
        }

        public void OnSortChanged(
            CollectionSortField sortField,
            CollectionSortDirection sortDirection)
        {
            _model.SetSort(sortField, sortDirection);
            Render();
        }

        public void OnItemClicked(int itemId)
        {
            if (itemId <= 0)
            {
                return;
            }

            _model.SelectItem(itemId);
            Render();

            UIManager.Instance.OpenPopupUI<ItemDetailPopup>(
                null,
                popup =>
                {
                    _detailPopup = popup;
                    popup.SetOnClosed(OnDetailPopupClosed);
                    popup.Bind(_model.GetDetail(itemId), OnSynthesizeClicked);
                });
        }

        public void OnSynthesizeClicked(int itemId)
        {
            if (!_model.TryGetSynthesisTarget(
                    itemId,
                    out int characterId,
                    out string errorMessage))
            {
                UIManager.Instance.ShowToast(errorMessage);
                RefreshDetail();
                return;
            }

            _model.MarkSynthesisRequested(itemId);
            RefreshDetail();

            if (!_assetCommands.RequestSynthesis(characterId))
            {
                _model.ClearSynthesisRequest(itemId);
                RefreshDetail();
                UIManager.Instance.ShowToast("无法发起合成请求");
            }
        }

        private void OnAssetLoadStarted(PlayerAssetLoadStartedEvent evt)
        {
            _model.SetLoading();
            Render();
        }

        private void OnAssetLoadCompleted(PlayerAssetLoadCompletedEvent evt)
        {
            _model.Rebuild();
            Render();
        }

        private void OnAssetLoadFailed(PlayerAssetLoadFailedEvent evt)
        {
            _model.SetFailure(evt.ErrorMessage);
            Render();
        }

        private void OnSynthesisCompleted(PlayerAssetSynthesisCompletedEvent evt)
        {
            _model.ClearSynthesisRequest(evt.ShardItemId);
            _model.Rebuild();
            Render();
            RefreshDetail();
            UIManager.Instance.ShowToast("合成成功");
        }

        private void OnSynthesisFailed(PlayerAssetSynthesisFailedEvent evt)
        {
            ItemDetailViewData detail = GetSelectedDetail();
            if (detail != null && detail.TargetCharacterId == evt.CharacterId)
            {
                _model.ClearSynthesisRequest(detail.ItemId);
            }

            Render();
            RefreshDetail();
            if (!string.IsNullOrWhiteSpace(evt.ErrorMessage))
            {
                UIManager.Instance.ShowToast(evt.ErrorMessage);
            }
        }

        private void OnGachaCompleted(PlayerAssetGachaCompletedEvent evt)
        {
            _model.Rebuild();
            Render();
            RefreshDetail();
        }

        private void OnDetailPopupClosed()
        {
            _model.ClearSelection();
            _detailPopup = null;
            Render();
        }

        private void Refresh()
        {
            _model.Rebuild();
            Render();
        }

        private void Render()
        {
            _view?.Render(_model.State);
        }

        private void RefreshDetail()
        {
            if (_detailPopup == null || !_model.SelectedItemId.HasValue)
            {
                return;
            }

            _detailPopup.Render(
                _model.GetDetail(_model.SelectedItemId.Value));
        }

        private ItemDetailViewData GetSelectedDetail()
        {
            return _model.SelectedItemId.HasValue
                ? _model.GetDetail(_model.SelectedItemId.Value)
                : null;
        }
    }
}

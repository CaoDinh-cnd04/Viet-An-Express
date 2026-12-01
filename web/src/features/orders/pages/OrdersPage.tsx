import { useCallback, useMemo, useState } from 'react';
import { useI18n } from '@/shared/i18n';
import { Button, Card, EmptyState, Pagination } from '@/shared/ui';
import { useOrders } from '../api';
import { DELETE_REQUEST_TOPIC, NewSupportRequestDialog } from '@/features/support';
import { PERMISSIONS, useCan, useSession } from '@/features/auth';
import { DeleteOrderDialog } from '../components/DeleteOrderDialog';
import { OrderDrawer } from '../components/OrderDrawer';
import { OrderFilterBar } from '../components/OrderFilterBar';
import { OrderOverview } from '../components/OrderOverview';
import { OrderSummaryBar, PageSizeSelect } from '../components/OrderSummaryBar';
import { OrdersTable } from '../components/OrdersTable';
import { useOrderFilters } from '../hooks/useOrderFilters';
import { useDeleteOrder, useExportOrders, usePrintDocuments, useRestoreOrder } from '../mutations';
import { useOrdersDeleted, useOrdersSource } from '../source';
import type { Order, OrderActions, OrderSortField } from '../types';
import styles from './OrdersPage.module.css';

/**
 * "Đơn hàng của tôi". Bọc trong OrdersSourceContext = 'managed' (ManagedOrdersPage) thì thành trang đơn mọi khách
 * nhân viên Việt An phụ trách: cùng giao diện, không báo sự cố (tạo / copy đơn vẫn chọn khách như cũ).
 * Bọc trong OrdersDeletedContext = true (DeletedOrdersPage, 12/11/2026) thì thành mục "Đơn đã xóa": không ô trạng thái,
 * không in / xuất; nhân viên Việt An khôi phục, khách gửi hỗ trợ.
 * Đơn chưa đi: nhân viên Việt An xóa (nhập lý do), khách gửi yêu cầu xóa đơn cho CS (hộp gửi yêu cầu, chủ đề "Yêu cầu xóa đơn").
 */
export default function OrdersPage() {
  const { t } = useI18n();
  const managed = useOrdersSource() === 'managed';
  const deleted = useOrdersDeleted();
  const staff = useCan()(PERMISSIONS.managedOrders);
  const session = useSession();
  const admin = session.data?.status === 'authenticated' && session.data.user.isAdministrator === true;
  const deleteOrder = useDeleteOrder();
  const restoreOrder = useRestoreOrder();
  const print = usePrintDocuments();
  const exportOrders = useExportOrders();
  const { filters, update, reset } = useOrderFilters();
  const { data, isFetching, isError, refetch } = useOrders(filters);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  // Đổi tìm kiếm / bộ lọc → bỏ tick cũ (20/11/2026: đơn tick ở lần tìm trước bị cộng vào "In bill (n)" dù không còn trên bảng).
  // Chuyển trang / sắp xếp thì giữ để tick nhiều trang.
  const { q, searchField, status, type, fromDate, toDate, weightFrom, weightTo } = filters;
  const filterKey = JSON.stringify([q, searchField, status, type, fromDate, toDate, weightFrom, weightTo]);
  const [selectedFor, setSelectedFor] = useState(filterKey);
  if (selectedFor !== filterKey) {
    setSelectedFor(filterKey);
    setSelected(new Set());
  }
  const [openOrder, setOpenOrder] = useState<Order | null>(null);
  // Hộp gửi yêu cầu cho CS: báo sự cố / hỗ trợ (topic trống) hoặc khách yêu cầu xóa đơn chưa đi.
  const [issue, setIssue] = useState<{ order: Order; topic?: string } | null>(null);
  const [toDelete, setToDelete] = useState<Order | null>(null);
  const { mutate: restore } = restoreOrder;
  const actions = useMemo<OrderActions>(() => ({
    onOpen: setOpenOrder,
    onReportIssue: order => setIssue({ order }),
    onDelete: order => (staff ? setToDelete(order) : setIssue({ order, topic: DELETE_REQUEST_TOPIC })),
    onRestore: order => {
      if (window.confirm(t('Khôi phục đơn {bill}? Đơn sẽ quay lại Đơn hàng của tôi với số bill cũ.', { bill: order.bill }))) restore(order.bill, { onSuccess: () => setOpenOrder(null) });
    }
  }), [staff, restore, t]);

  const items = data?.items ?? [];
  const summary = data?.summary;

  const onSort = (field: OrderSortField) =>
    update({ sortBy: field, sortDir: filters.sortBy === field && filters.sortDir === 'asc' ? 'desc' : 'asc' });

  const toggle = (bill: string) =>
    setSelected(prev => {
      const next = new Set(prev);
      if (next.has(bill)) next.delete(bill);
      else next.add(bill);
      return next;
    });

  const toggleAll = (checked: boolean) =>
    setSelected(prev => {
      const next = new Set(prev);
      items.forEach(o => (checked ? next.add(o.bill) : next.delete(o.bill)));
      return next;
    });

  const closeDrawer = useCallback(() => setOpenOrder(null), []);

  return (
    <>

      {/* Ô trạng thái + dòng tổng trên nền trang; khung riêng bên dưới: bộ lọc + Xóa lọc + In nhiều bill + Xuất bảng kê */}
      {deleted ? (
        <p className={styles.deletedNote}>
          {t(staff
            ? 'Đơn chưa đi đã bị xóa — vẫn lưu trong hệ thống. Bấm biểu tượng khôi phục để đưa đơn về lại danh sách với số bill cũ.'
            : 'Đơn đã bị xóa theo yêu cầu — vẫn lưu trong hệ thống. Có thể copy để tạo đơn mới, hoặc gửi hỗ trợ nếu cần khôi phục.')}
        </p>
      ) : (
      <OrderOverview
        status={filters.status}
        onStatusChange={status => update({ status })}
        counts={summary?.statusCounts}
        totalPieces={summary?.totalPieces ?? 0}
        totalWeight={summary?.totalWeight ?? 0}
        totalRows={data?.total ?? 0}
      />
      )}

      <div className={styles.panel}>
        <OrderFilterBar
          filters={filters}
          onChange={update}
          onReset={reset}
          historyLimit={admin ? 'none' : staff ? 'staff' : 'customer'}
          actions={deleted ? undefined : (
            <OrderSummaryBar
              selectedCount={selected.size}
              pageCount={items.length}
              total={data?.total ?? 0}
              onBulkPrint={(docs, scope) => void print(scope === 'page' ? items.map(o => o.bill) : [...selected], docs)}
              onExport={scope => exportOrders.mutate({ filters, scope })}
              exporting={exportOrders.isPending}
            />
          )}
        />
      </div>

      <Card flush>
        {isError ? (
          <EmptyState
            title="Không tải được danh sách đơn"
            description="Kiểm tra kết nối tới máy chủ rồi thử lại."
            action={<Button onClick={() => void refetch()}>{t('Thử lại')}</Button>}
          />
        ) : (
          <OrdersTable
            orders={items}
            offset={((data?.page ?? 1) - 1) * filters.pageSize}
            sortBy={filters.sortBy}
            sortDir={filters.sortDir}
            onSort={onSort}
            selected={selected}
            onToggle={toggle}
            onToggleAll={toggleAll}
            actions={actions}
            loading={isFetching}
          />
        )}

        <footer className={styles.footer}>
          <span className={styles.footerLeft}>
            {t('{n} đơn hàng', { n: data?.total ?? 0 })}
            <PageSizeSelect value={filters.pageSize} onChange={pageSize => update({ pageSize })} />
          </span>
          {data && (
            <Pagination page={data.page} totalPages={data.totalPages} total={data.total} pageSize={data.pageSize} onChange={page => update({ page })} />
          )}
        </footer>
      </Card>

      <OrderDrawer order={openOrder} onClose={closeDrawer} actions={actions} />
      {issue && !managed && (
        <NewSupportRequestDialog open preset={{ kind: 'ho_tro', bill: issue.order.bill, topic: issue.topic }} onClose={() => setIssue(null)} />
      )}
      {toDelete && (
        <DeleteOrderDialog
          order={toDelete}
          busy={deleteOrder.isPending}
          onCancel={() => setToDelete(null)}
          onConfirm={reason => deleteOrder.mutate({ bill: toDelete.bill, reason }, { onSuccess: () => { setToDelete(null); setOpenOrder(null); } })}
        />
      )}
    </>
  );
}
